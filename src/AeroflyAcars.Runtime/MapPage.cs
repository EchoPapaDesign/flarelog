namespace AeroflyAcars.Runtime;

/// <summary>
/// Das Display (Flight Tracking). Leaflet kommt von unpkg, die Kartenkacheln von OpenStreetMap
/// (abgedunkelt per CSS). Alles andere ist hier eingebettet.
/// </summary>
public static class MapPage
{
    public const string Html = """
<!doctype html>
<html lang="de">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Flarelog</title>
<link rel="stylesheet" href="https://unpkg.com/leaflet@1.9.4/dist/leaflet.css">
<script src="https://unpkg.com/leaflet@1.9.4/dist/leaflet.js"></script>
<style>
  :root {
    --bg: #0c0e11; --panel: #12151a; --panel2: #171b21; --line: #232831;
    --text: #e7e9ec; --muted: #8b93a0; --dim: #5d6573;
    --accent: #3fd68a; --accent-dim: rgba(63, 214, 138, .14);
    --warn: #f2b43c; --bad: #f05a5a; --route: #9aa4b2;
    --logw: 360px;   /* rechte Spalte (Flight Log) */
  }
  * { box-sizing: border-box; }
  html, body { height: 100%; margin: 0; background: var(--bg); color: var(--text);
    font: 14px/1.4 "Segoe UI", system-ui, sans-serif; overflow: hidden; }
  .num { font-variant-numeric: tabular-nums; }

  .app { display: grid; grid-template-columns: 60px minmax(0, 1fr) var(--logw); height: 100vh; }

  /* linke Leiste */
  .rail { background: var(--panel); border-right: 1px solid var(--line); display: flex; flex-direction: column;
    align-items: center; padding-top: 14px; gap: 18px; }
  .logo { width: 34px; height: 34px; display: grid; place-items: center; }
  .logo svg { display: block; }
  .rail .nav { width: 40px; height: 40px; border-radius: 8px; display: grid; place-items: center; color: var(--muted); }
  .rail .nav.active { background: #fff; color: #111; }

  /* Mitte */
  .main { display: grid; grid-template-rows: 44px 48px auto minmax(0, 1fr); grid-template-columns: minmax(0, 1fr);
    min-width: 0; overflow: hidden; }
  .topbar { display: flex; align-items: center; gap: 22px; padding: 0 20px; border-bottom: 1px solid var(--line);
    background: var(--panel); min-width: 0; overflow: hidden; white-space: nowrap; }
  .topbar .title { color: var(--muted); }
  .simac { color: var(--text); font-size: 13px; white-space: nowrap; }
  .simac::before { content: "✈"; color: var(--muted); margin-right: 6px; }
  .conn { display: flex; align-items: center; gap: 8px; color: var(--dim); }
  .conn i { width: 8px; height: 8px; border-radius: 50%; background: var(--dim); }
  .conn.ok { color: var(--accent); } .conn.ok i { background: var(--accent); }
  .conn.pause { color: var(--warn); } .conn.pause i { background: var(--warn); }

  .flightbar { display: flex; align-items: center; gap: 16px; padding: 0 20px; border-bottom: 1px solid var(--line);
    white-space: nowrap; overflow: hidden; }
  .tracking { display: flex; align-items: center; gap: 7px; color: var(--muted); }
  .tracking i { width: 8px; height: 8px; border-radius: 50%; background: var(--dim); }
  .tracking.on i { background: var(--accent); }
  .tracking.on { color: var(--text); }
  #fn { font-weight: 700; font-size: 15px; }
  #rt { color: var(--muted); letter-spacing: .02em; }
  .badge { border: 1px solid var(--accent); color: var(--accent); border-radius: 4px; padding: 0 6px; font-size: 12px;
    font-weight: 600; display: none; }
  #ac { color: var(--muted); overflow: hidden; text-overflow: ellipsis; }
  .spacer { flex: 1; }
  #tod { color: var(--muted); }

  .stats { display: grid; grid-template-columns: repeat(6, minmax(0, 1fr)); border-bottom: 1px solid var(--line); }
  .stat { padding: 10px 20px; position: relative; min-width: 0; }
  .stat label { display: block; font-size: 11px; letter-spacing: .06em; color: var(--muted); text-transform: uppercase;
    white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  .stat b { display: block; font-size: 18px; font-weight: 600; white-space: nowrap; }
  .stat:first-child::after { content: ""; position: absolute; left: 0; right: 0; bottom: -1px; height: 3px; background: var(--text); }
  .up { color: var(--accent); } .down { color: var(--warn); }

  .content { position: relative; min-height: 0; }
  #map { position: absolute; inset: 0; background: #0b0d10; }
  .leaflet-container { background: #0b0d10; font: inherit; }
  .dark-tiles { filter: invert(1) hue-rotate(180deg) brightness(.82) contrast(.92) saturate(.35); }
  .leaflet-control-attribution { background: rgba(12,14,17,.7) !important; color: var(--dim) !important; }
  .leaflet-control-attribution a { color: var(--muted) !important; }
  .leaflet-bar a { background: var(--panel2) !important; color: var(--text) !important; border-color: var(--line) !important; }
  .wpt-label { background: none; border: none; box-shadow: none; color: var(--muted); font-size: 11px; font-weight: 600; }
  .wpt-label::before { display: none; }
  .wpt-label.apt { color: #f05a5a; font-size: 12px; font-weight: 700; }
  /* Wegpunkt beim Drüberfahren: kleines helles Kärtchen wie bei SimBrief, gut lesbar auf der orangen Route */
  .leaflet-tooltip.wpt-label:not(.apt) { background: #fff; color: #111; border-radius: 4px; padding: 2px 7px;
    font-size: 12px; font-weight: 700; letter-spacing: .02em; box-shadow: 0 2px 8px rgba(0,0,0,.5); }

  .follow { position: absolute; right: 12px; bottom: 26px; z-index: 500; background: var(--panel2); border: 1px solid var(--line);
    border-radius: 6px; padding: 6px 10px; color: var(--muted); font-size: 12px; cursor: pointer; user-select: none; }
  .follow.on { color: var(--accent); border-color: var(--accent); }
  /* Gleitpfad im Anflug: Seitenansicht oben rechts auf der Karte */
  .glide { position: absolute; right: 12px; top: 12px; z-index: 550; width: 360px; display: none;
    background: rgba(18,21,26,.94); border: 1px solid var(--line); border-radius: 10px; padding: 10px 12px 8px; }
  .glide.show { display: block; }
  .glide .gh { display: flex; justify-content: space-between; align-items: baseline; gap: 8px; }
  .glide .gt { font-size: 11px; letter-spacing: .06em; color: var(--muted); text-transform: uppercase; }
  .glide .gd { font-size: 13px; font-weight: 600; }
  .glide .gd.l0 { color: var(--accent); } .glide .gd.l1 { color: var(--warn); } .glide .gd.l2 { color: var(--bad); }
  .glide svg { display: block; width: 100%; height: auto; margin-top: 4px; }
  .glide .gv { display: flex; gap: 14px; font-size: 12px; color: var(--muted); margin-top: 2px; }
  .glide .gv b { color: var(--text); font-weight: 500; }
  /* Ansagen-Panel (wie ein PA-Panel im Cockpit): Knopf unten links auf der Karte, darüber die Liste */
  .pabtn { right: auto; left: 12px; display: none; }
  .pabtn.open { color: var(--text); border-color: var(--muted); }
  .pamenu { position: absolute; left: 12px; bottom: 62px; z-index: 600; width: 240px; display: none;
    background: rgba(18,21,26,.97); border: 1px solid var(--line); border-radius: 10px; padding: 10px;
    box-shadow: 0 8px 30px rgba(0,0,0,.5); }
  .pamenu.show { display: block; }
  .pamenu .patitle { font-size: 11px; letter-spacing: .06em; color: var(--muted); text-transform: uppercase; margin: 0 2px 8px; }
  .pamenu button { display: flex; justify-content: space-between; align-items: center; width: 100%; text-align: left;
    background: var(--panel2); color: var(--text); border: 1px solid var(--line); border-radius: 6px; padding: 7px 10px;
    margin-bottom: 5px; font: inherit; font-size: 13px; cursor: pointer; }
  .pamenu button:hover { border-color: var(--accent); }
  .pamenu button small { color: var(--dim); font-size: 11px; }
  .pamenu button.stop { justify-content: center; color: var(--warn); margin: 8px 0 0; }
  .newsnote { border: 1px solid var(--warn); border-left-width: 4px; background: rgba(242,180,60,.08); border-radius: 6px;
    padding: 10px 12px; margin: 8px 0 10px; line-height: 1.5; }
  .cuegrid { display: grid; grid-template-columns: 1fr auto; gap: 6px 12px; align-items: center; margin-top: 10px; }
  .cuegrid span { font-size: 13px; }
  /* Einrichtungs-Check: erscheint, solange noch nie Daten von Aerofly angekommen sind */
  .setupcard { position: absolute; left: 50%; top: 50%; transform: translate(-50%, -50%); z-index: 650; width: min(520px, 90%);
    background: rgba(18,21,26,.97); border: 1px solid var(--line); border-radius: 12px; padding: 18px 22px;
    box-shadow: 0 10px 40px rgba(0,0,0,.5); display: none; }
  .setupcard.show { display: block; }
  .setupcard h3 { margin: 0 0 12px; font-size: 16px; display: flex; align-items: center; }
  .setupcard h3 .btn { margin-left: auto; }
  .setupcard ol { margin: 12px 0 8px; padding-left: 20px; line-height: 1.55; font-size: 13px; }
  .setup-status { display: flex; gap: 18px; font-size: 13px; }
  .dotline { display: flex; align-items: center; gap: 7px; color: var(--muted); }
  .dotline i { width: 9px; height: 9px; border-radius: 50%; background: var(--warn); }
  .dotline.ok { color: var(--accent); } .dotline.ok i { background: var(--accent); }

  .banner { position: absolute; left: 50%; top: 16px; transform: translateX(-50%); z-index: 600;
    background: rgba(18,21,26,.95); border: 1px solid var(--line); border-radius: 10px; padding: 8px 18px;
    color: var(--warn); font-weight: 600; display: none; }

  .toast { position: absolute; left: 50%; top: 28px; transform: translate(-50%, -12px); z-index: 700; opacity: 0;
    transition: opacity .35s, transform .35s; pointer-events: none;
    background: rgba(18,21,26,.96); border: 1px solid var(--line); border-radius: 14px; padding: 16px 30px; text-align: center;
    box-shadow: 0 10px 40px rgba(0,0,0,.5); }
  .toast.show { opacity: 1; transform: translate(-50%, 0); }
  .toast .t1 { font-size: 12px; letter-spacing: .1em; color: var(--muted); text-transform: uppercase; }
  .toast .t2 { font-size: 40px; font-weight: 700; line-height: 1.15; }
  .toast .t3 { font-size: 18px; font-weight: 700; }
  .Good { color: var(--accent); } .Mediocre { color: var(--warn); } .Hard { color: var(--bad); }

  /* rechte Spalte */
  /* Spalte: Kopf, Bedingungen, Route (optional), Flight Log (scrollt), Landung (optional), Fußzeile.
     Flex statt Grid: ausgeblendete Blöcke verschieben sonst die Zeilen, und Landung und Fußzeile überlappen. */
  .log { background: var(--panel); border-left: 1px solid var(--line); display: flex; flex-direction: column;
    min-height: 0; overflow: hidden; }
  .log > * { flex: none; }
  .log > #events { flex: 1 1 auto; min-height: 0; }
  .conds { border-bottom: 1px solid var(--line); padding: 10px 18px; font-size: 12px; }
  .conds .cond { display: flex; align-items: center; justify-content: space-between; margin-bottom: 6px; }
  .conds .cond > span { color: var(--muted); letter-spacing: .06em; text-transform: uppercase; font-size: 11px; }
  .seg { display: inline-flex; border: 1px solid var(--line); border-radius: 5px; overflow: hidden; }
  .seg button { font: inherit; font-size: 12px; border: 0; background: var(--panel2); color: var(--muted); padding: 3px 10px; cursor: pointer; }
  .seg button + button { border-left: 1px solid var(--line); }
  .seg button.on { background: var(--accent-dim); color: var(--accent); font-weight: 600; }
  .conds .cstat { color: var(--muted); margin-top: 2px; }
  .conds input { width: 92px; font: inherit; font-size: 12px; text-transform: uppercase; background: var(--panel2);
    color: var(--text); border: 1px solid var(--line); border-radius: 5px; padding: 3px 8px; }
  .conds .cinfo { color: var(--dim); font-size: 11px; margin-top: 4px; }
  .routecard { border-bottom: 1px solid var(--line); padding: 10px 18px; font-size: 12px; display: none; }
  .routecard .rc-row { display: flex; align-items: baseline; gap: 8px; }
  .routecard .rc-tag { font-size: 10px; letter-spacing: .08em; color: var(--muted); border: 1px solid var(--line);
    border-radius: 3px; padding: 0 4px; min-width: 28px; text-align: center; }
  .routecard b { font-size: 13px; }
  .routecard .rc-proc { color: var(--muted); }
  .routecard .rc-wpts { color: var(--dim); margin: 5px 0 5px 10px; padding-left: 26px; border-left: 1px dashed var(--line);
    line-height: 1.5; display: -webkit-box; -webkit-line-clamp: 3; -webkit-box-orient: vertical; overflow: hidden; }
  .routecard .rc-src { color: var(--dim); font-size: 11px; margin-top: 4px; }
  .log h2 { margin: 0; height: 52px; padding: 0 18px; display: flex; align-items: center; font-size: 13px; letter-spacing: .1em; color: var(--muted); border-bottom: 1px solid var(--line); }
  #events { overflow-y: auto; padding: 8px 18px 14px; }
  .ev { position: relative; padding: 8px 0 8px 14px; }
  .ev time { display: block; font-size: 12px; color: var(--dim); }
  .ev.phase::before { content: ""; position: absolute; left: 0; top: 14px; width: 6px; height: 6px; border-radius: 50%; background: var(--text); }
  .ev.note span { color: var(--muted); }
  .empty { color: var(--dim); padding: 14px 0; }

  .landing { border-top: 1px solid var(--line); padding: 12px 18px; display: none; max-height: 58vh; overflow-y: auto; }
  .landing .row { display: flex; align-items: baseline; justify-content: space-between; }
  .landing .big { font-size: 24px; font-weight: 700; }
  .landing .sub { color: var(--muted); font-size: 12px; }
  /* Flugbetrieb und Bahnskizze (Landungskarte und Logbuch) */
  .ops { margin-top: 10px; }
  .ops .grade { font-weight: 700; }
  .ops .oe { position: relative; padding: 2px 0 2px 14px; font-size: 12px; color: var(--muted); line-height: 1.45; }
  .ops .oe::before { content: ""; position: absolute; left: 1px; top: 8px; width: 6px; height: 6px; border-radius: 50%; background: var(--warn); }
  .ops .oe.l2::before { background: var(--bad); }
  .rwy { margin-top: 10px; }
  .rwy svg { display: block; width: 100%; height: auto; }
  .rwy .rv { display: grid; grid-template-columns: auto 1fr; gap: 2px 12px; font-size: 12px; margin-top: 4px; }
  .rwy .rv span { color: var(--muted); }

  .footer { border-top: 1px solid var(--line); display: grid; grid-template-columns: 1fr 1fr 1fr; padding: 12px 18px; gap: 10px; }
  .footer label { display: block; font-size: 11px; letter-spacing: .06em; color: var(--muted); text-transform: uppercase; }
  .footer b { font-size: 15px; }
  .footer small { color: var(--muted); font-weight: 400; }

  .rail button.nav { border: 0; background: none; cursor: pointer; }
  .rail button.nav:hover { color: var(--text); background: var(--panel2); }
  .rail .nav.active, .rail button.nav.active:hover { background: #fff; color: #111; }
  .rail .nav { position: relative; }
  .rail .badge-dot { position: absolute; top: 2px; right: 2px; min-width: 16px; height: 16px; border-radius: 8px; padding: 0 4px;
    background: var(--bad); color: #fff; font-size: 10px; font-weight: 700; line-height: 16px; text-align: center; display: none; }
  .rail .bottom { margin-top: auto; margin-bottom: 14px; display: flex; flex-direction: column; gap: 10px; }
  #notice { margin-left: auto; color: var(--dim); font-size: 12px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; max-width: 55%; }

  .log h2 .actions { margin-left: auto; display: flex; gap: 6px; }
  .btn { font: inherit; font-size: 12px; font-weight: 600; letter-spacing: 0; border-radius: 5px; padding: 5px 10px;
    cursor: pointer; border: 1px solid var(--line); background: var(--panel2); color: var(--text); }
  .btn:hover { border-color: var(--muted); }
  .btn.primary { background: #fff; color: #111; border-color: #fff; }
  .btn.warn { color: var(--warn); border-color: rgba(242,180,60,.5); }
  .btn:disabled { opacity: .45; cursor: default; }

  /* Jedes Symbol links öffnet eine eigene Ansicht im Kartenbereich – wie ein Kapitel. Leiste und Flight Log
     bleiben sichtbar und bedienbar; ein anderes Symbol wechselt direkt die Ansicht. */
  .overlay { position: fixed; top: 0; bottom: 0; left: 60px; right: var(--logw); background: var(--bg); z-index: 2000; display: none; }
  .overlay.show { display: block; }
  .news h4 { margin: 18px 0 6px; font-size: 13px; color: var(--accent); }
  .news h4:first-of-type { margin-top: 0; }
  .news ul { margin: 0; padding-left: 18px; color: var(--text); font-size: 13px; line-height: 1.5; }
  .news li { margin-bottom: 5px; }
  .news code { font: 12px ui-monospace, Consolas, monospace; background: var(--panel2); padding: 0 4px; border-radius: 3px; }
  .wxraw { margin: 4px 0 6px; padding: 10px 12px; background: var(--panel2); border: 1px solid var(--line); border-radius: 6px;
    font: 13px/1.55 ui-monospace, Consolas, monospace; color: var(--text); white-space: pre-wrap; word-break: break-word; }
  .sheet { position: absolute; inset: 0; background: var(--panel); padding: 22px 28px; overflow-y: auto; }
  .sheet > * { max-width: 620px; }
  .sheet .conds { border: 0; padding: 0; font-size: 13px; }
  .sheet .conds input[type=text] { flex: none; width: 92px; }
  .sheet h3 { margin: 0 0 18px; font-size: 16px; display: flex; align-items: center; }
  .sheet h3 .btn { margin-left: auto; }
  .field { margin-bottom: 18px; }
  .field > label { display: block; font-size: 11px; letter-spacing: .06em; color: var(--muted); text-transform: uppercase; margin-bottom: 6px; }
  .field .row { display: flex; gap: 8px; }
  .field select { appearance: auto; }
  .field input[type=text] { flex: 1; min-width: 0; font: inherit; color: var(--text); background: var(--bg); border: 1px solid var(--line);
    border-radius: 5px; padding: 7px 10px; }
  .field input[type=text]:focus { outline: none; border-color: var(--accent); }
  .check { display: flex; align-items: center; gap: 8px; margin-top: 8px; color: var(--text); cursor: pointer; }
  .hint { color: var(--dim); font-size: 12px; margin-top: 6px; word-break: break-all; }
  .hint a { color: var(--accent); }
  .sheet hr { border: 0; border-top: 1px solid var(--line); margin: 20px 0; }

  /* Eigene Rückfrage statt des Browser-Fensters: sieht überall gleich aus, ohne „localhost:8080 enthält“ */
  .askbox { position: fixed; inset: 0; z-index: 4000; background: rgba(0,0,0,.55); display: none; align-items: center; justify-content: center; }
  .askbox.show { display: flex; }
  .askcard { width: min(440px, 90vw); background: var(--panel2); border: 1px solid var(--line); border-radius: 12px; padding: 20px 22px;
    box-shadow: 0 20px 60px rgba(0,0,0,.6); }
  .asktitle { font-size: 11px; letter-spacing: .1em; color: var(--muted); text-transform: uppercase; margin-bottom: 8px; }
  .asktext { font-size: 14px; line-height: 1.5; color: var(--text); margin-bottom: 18px; }
  .askbtns { display: flex; justify-content: flex-end; gap: 8px; }
  .askbtns .btn { padding: 7px 16px; }
  .btn.danger { background: var(--bad); border-color: var(--bad); color: #fff; }
  .snack { position: fixed; left: 50%; bottom: 24px; transform: translate(-50%, 20px); z-index: 3000; opacity: 0;
    transition: opacity .25s, transform .25s; background: var(--panel2); border: 1px solid var(--line); border-radius: 8px;
    padding: 10px 16px; max-width: 70vw; pointer-events: none; }
  .snack.show { opacity: 1; transform: translate(-50%, 0); }
  .snack.bad { border-color: var(--bad); }

  .bookings { display: flex; flex-direction: column; gap: 8px; margin-top: 10px; }
  .booking { border: 1px solid var(--line); border-radius: 8px; padding: 10px 12px; cursor: pointer; background: var(--bg); }
  .booking:hover { border-color: var(--muted); }
  .booking.sel { border-color: var(--accent); background: var(--accent-dim); }
  .booking .l1 { display: flex; justify-content: space-between; font-weight: 600; }
  .booking .l2 { color: var(--muted); font-size: 12px; margin-top: 2px; }
  .field input[type=password] { flex: 1; min-width: 0; font: inherit; color: var(--text); background: var(--bg); border: 1px solid var(--line);
    border-radius: 5px; padding: 7px 10px; }
  .field input[type=password]:focus { outline: none; border-color: var(--accent); }
  .ok-text { color: var(--accent); }
  .field select, .field textarea { flex: 1; min-width: 0; font: inherit; color: var(--text); background: var(--bg);
    border: 1px solid var(--line); border-radius: 5px; padding: 7px 10px; }
  .field textarea { min-height: 70px; resize: vertical; }
  .sum { display: grid; grid-template-columns: 1fr 1fr; gap: 8px 16px; margin-bottom: 18px; }
  .sum div label { display: block; font-size: 11px; letter-spacing: .06em; color: var(--muted); text-transform: uppercase; }
  .sum div b { font-size: 15px; }
  .warnbox { border: 1px solid rgba(242,180,60,.5); color: var(--warn); border-radius: 6px; padding: 8px 10px; font-size: 12px; margin-bottom: 14px; }
  .booking .suffix { color: var(--dim); font-weight: 400; font-size: 12px; margin-left: 6px; }
  #bookingTag { color: var(--accent); font-size: 12px; border: 1px solid var(--accent); border-radius: 4px; padding: 0 6px; display: none; }

  /* Logbuch: Liste mit Summen; ein Flug öffnet Karte (links) und Daten (rechts) */
  .lb > * { max-width: 760px; }
  .lb-totals { display: grid; grid-template-columns: repeat(6, minmax(0, 1fr)); gap: 8px; margin-bottom: 16px; }
  .lb-totals div { background: var(--bg); border: 1px solid var(--line); border-radius: 8px; padding: 8px 10px; min-width: 0; }
  .lb-totals label { display: block; font-size: 10px; letter-spacing: .06em; color: var(--muted); text-transform: uppercase;
    white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  .lb-totals b { font-size: 16px; white-space: nowrap; }
  .lb-totals small { display: block; color: var(--dim); font-size: 11px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  .booking .l1 .lb-date { color: var(--muted); font-weight: 400; font-size: 12px; }
  .lb-part { color: var(--warn); font-size: 11px; border: 1px solid rgba(242,180,60,.5); border-radius: 3px; padding: 0 4px; margin-left: 6px; font-weight: 600; }
  .lb-detail { position: absolute; inset: 0; background: var(--panel); display: flex; flex-direction: column; }
  .lb-head { height: 52px; flex: none; display: flex; align-items: center; gap: 12px; padding: 0 16px; border-bottom: 1px solid var(--line);
    white-space: nowrap; overflow: hidden; }
  .lb-head b { font-size: 15px; }
  .lb-sub { color: var(--muted); font-size: 12px; overflow: hidden; text-overflow: ellipsis; }
  .lb-body { flex: 1; min-height: 0; display: grid; grid-template-columns: minmax(0, 1fr) 300px; }
  #lbMap { position: relative; min-height: 0; background: #0b0d10; }
  /* 3D-Ansicht des Flugwegs im Logbuch (liegt über der 2D-Karte) */
  .map3dbtn { position: absolute; top: 10px; right: 10px; z-index: 1101; min-width: 46px; }
  .map3dbtn.on { color: var(--accent); border-color: var(--accent); }
  .lb3d { position: absolute; inset: 0; z-index: 1100; display: none; background: #0b0d10; }
  .lb3d.show { display: block; }
  /* Über dem Horizont: dezenter Nachthimmel statt Schwarz */
  #lb3dMap { position: absolute; inset: 0; background: linear-gradient(180deg, #0e1622 0%, #1b2a3c 38%, #2a3b50 52%, #0b0d10 70%); }
  .lb3dbar { position: absolute; left: 10px; bottom: 10px; z-index: 2; display: flex; gap: 6px; align-items: center; flex-wrap: wrap;
    background: rgba(18,21,26,.92); border: 1px solid var(--line); border-radius: 8px; padding: 6px 8px; font-size: 12px; color: var(--muted); max-width: calc(100% - 20px); }
  .lb3dbar .btn { padding: 4px 9px; font-size: 12px; }
  .lb3dbar .btn.on { color: var(--accent); border-color: var(--accent); }
  .lb3dmsg { position: absolute; inset: 0; display: flex; align-items: center; justify-content: center; text-align: center; padding: 30px; color: var(--muted); font-size: 13px; }
  .lb-side { border-left: 1px solid var(--line); padding: 16px 18px; overflow-y: auto; }
  .lb-side .sum { grid-template-columns: 1fr 1fr; }
  .lb-side .sum b { font-size: 14px; }
  #lbdPhases .ev { padding: 5px 0 5px 14px; }
  #lbdPhases .ev.phase::before { top: 11px; }
  @media (max-width: 1180px) {
    .lb-totals { grid-template-columns: repeat(3, minmax(0, 1fr)); }
    .lb-body { grid-template-columns: minmax(0, 1fr) 250px; }
  }

  ::-webkit-scrollbar { width: 8px; } ::-webkit-scrollbar-thumb { background: var(--line); border-radius: 4px; }
  /* Schmale Fenster (ab 1.000 px): rechte Spalte schmaler, Werte auf zwei Zeilen statt abgeschnitten.
     Steht am Ende, damit es die Grundregeln oben überschreibt. */
  @media (max-width: 1180px) {
    :root { --logw: 300px; }
    .stats { grid-template-columns: repeat(3, minmax(0, 1fr)); }
    .stat { padding: 8px 14px; }
    .stat b { font-size: 16px; }
    .stat:nth-child(-n+3) { border-bottom: 1px solid var(--line); }
    .topbar, .flightbar { gap: 12px; padding: 0 14px; }
  }
</style>
</head>
<body>
<div class="app">
  <aside class="rail">
    <div class="nav active" id="navFlight" title="Flight Tracking" style="cursor:pointer">
      <svg width="20" height="20" viewBox="0 0 24 24" fill="currentColor"><path d="M21 16v-2l-8-5V3.5a1.5 1.5 0 0 0-3 0V9l-8 5v2l8-2.5V19l-2 1.5V22l3.5-1 3.5 1v-1.5L13 19v-5.5z"/></svg>
    </div>
    <button class="nav" id="navLogbook" title="Logbuch: alle bisherigen Flüge">
      <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M4 19.5A2.5 2.5 0 0 1 6.5 17H20"/><path d="M6.5 2H20v20H6.5A2.5 2.5 0 0 1 4 19.5v-15A2.5 2.5 0 0 1 6.5 2z"/><path d="M9 7h7M9 11h5"/></svg>
    </button>
    <div class="bottom">
      <button class="nav" id="navAirline" title="Airline (Buchungen)">
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><rect x="3" y="7" width="18" height="13" rx="2"/><path d="M9 7V5a2 2 0 0 1 2-2h2a2 2 0 0 1 2 2v2"/></svg>
      </button>
      <button class="nav" id="navWeather" title="Wetter: METAR und TAF">
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M7 18h10a4 4 0 0 0 .6-7.95A6 6 0 0 0 6.2 9.1 4.5 4.5 0 0 0 7 18z"/></svg>
      </button>
      <button class="nav" id="navSettings" title="Einstellungen"><span class="badge-dot" id="updDot">1</span>
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.7 1.7 0 0 0 .3 1.8l.1.1a2 2 0 1 1-2.8 2.8l-.1-.1a1.7 1.7 0 0 0-1.8-.3 1.7 1.7 0 0 0-1 1.5V21a2 2 0 1 1-4 0v-.1a1.7 1.7 0 0 0-1.1-1.5 1.7 1.7 0 0 0-1.8.3l-.1.1a2 2 0 1 1-2.8-2.8l.1-.1a1.7 1.7 0 0 0 .3-1.8 1.7 1.7 0 0 0-1.5-1H3a2 2 0 1 1 0-4h.1a1.7 1.7 0 0 0 1.5-1.1 1.7 1.7 0 0 0-.3-1.8l-.1-.1a2 2 0 1 1 2.8-2.8l.1.1a1.7 1.7 0 0 0 1.8.3H9a1.7 1.7 0 0 0 1-1.5V3a2 2 0 1 1 4 0v.1a1.7 1.7 0 0 0 1 1.5 1.7 1.7 0 0 0 1.8-.3l.1-.1a2 2 0 1 1 2.8 2.8l-.1.1a1.7 1.7 0 0 0-.3 1.8V9a1.7 1.7 0 0 0 1.5 1H21a2 2 0 1 1 0 4h-.1a1.7 1.7 0 0 0-1.5 1z"/></svg>
      </button>
    </div>
  </aside>

  <section class="main">
    <header class="topbar">
      <span class="title">Flight Tracking</span>
      <span id="conn" class="conn"><i></i><span>Warte auf Aerofly …</span></span>
      <span id="simAc" class="simac" style="display:none" title="In Aerofly gewähltes Flugzeug"></span>
      <span id="notice"></span>
    </header>

    <div class="flightbar">
      <span id="trk" class="tracking"><i></i><span>Bereit</span></span>
      <b id="fn">–</b>
      <span id="rt">–</span>
      <span id="sb" class="badge">SB ✓</span>
      <span id="bookingTag">Buchung</span>
      <span id="liveTag" class="badge" style="display:none" title="Der Flug wird live an die Airline gesendet">LIVE</span>
      <span id="ac"></span>
      <span class="spacer"></span>
      <span id="tod" class="num"></span>
    </div>

    <div class="stats">
      <div class="stat"><label>Höhe</label><b id="alt" class="num">–</b></div>
      <div class="stat"><label>Groundspeed</label><b id="gs" class="num">–</b></div>
      <div class="stat"><label>Vertikal</label><b id="vs" class="num">–</b></div>
      <div class="stat"><label id="hdgLabel">Kurs (mw)</label><b id="hdg" class="num">–</b></div>
      <div class="stat"><label>Air Time</label><b id="air" class="num">–</b></div>
      <div class="stat"><label>DTG</label><b id="dtg" class="num">–</b></div>
    </div>

    <div class="content">
      <div id="map"></div>
      <div id="banner" class="banner">Simulator pausiert</div>
      <div id="toast" class="toast">
        <div class="t1">Touchdown</div>
        <div id="toastRate" class="t2 num">–</div>
        <div id="toastRating" class="t3">–</div>
      </div>
      <div id="follow" class="follow on">Flugzeug folgen</div>
      <div id="paBtn" class="follow pabtn" title="Kabinenansagen">Ansagen</div>
      <div id="glide" class="glide">
        <div class="gh"><span class="gt" id="glideTitle"></span><span class="gd" id="glideDev"></span></div>
        <div id="glidePic"></div>
        <div class="gv num"><span id="glideTarget"></span><span id="glideIs"></span><span id="glideVs"></span></div>
      </div>
      <div id="paMenu" class="pamenu"></div>
      <div id="setupCard" class="setupcard">
        <h3>Flarelog einrichten <button class="btn" id="btnSetupHide">Ausblenden</button></h3>
        <div class="setup-status"><span id="setupAerofly" class="dotline"><i></i><span>Aerofly FS 4 läuft</span></span>
          <span id="setupData" class="dotline"><i></i><span>Flugdaten kommen an</span></span></div>
        <ol>
          <li>Aerofly FS 4 starten und einen Flug laden – das Flugzeug steht am Gate oder auf der Bahn.</li>
          <li>In Aerofly: Hauptmenü → Einstellungen → Sonstiges (Miscellaneous).</li>
          <li>„Sende Fluginformation an IP-Adresse“ (Broadcast flight info to IP address) einschalten.</li>
          <li>Als IP-Adresse <b>127.0.0.1</b> und als Port <b id="setupPort">49002</b> eintragen.</li>
          <li>Windows: Fragt die Firewall nach Flarelog, auf „Zulassen“ klicken.</li>
        </ol>
        <div class="hint" style="word-break:normal">Sobald Daten ankommen, wird der Punkt grün und dieses Fenster schließt sich von selbst.
          Später wieder zu finden unter Einstellungen → Aerofly und Über Flarelog → „Einrichtung prüfen“.</div>
      </div>
    </div>
  </section>

  <aside class="log">
    <h2>FLIGHT LOG
      <span class="actions">
        <button class="btn primary" id="btnStart" style="display:none" title="Aufzeichnung jetzt beginnen">Start</button>
        <button class="btn warn" id="btnFinish" style="display:none" title="Aufzeichnung beenden und Bericht speichern">Beenden</button>
        <button class="btn primary" id="btnSubmit" style="display:none" title="Flug als PIREP an die Airline senden">An Airline senden</button>
        <button class="btn" id="btnSubmitted" style="display:none" title="PIREP auf der Airline-Webseite ansehen">PIREP ✓</button>
        <button class="btn" id="btnCopy" style="display:none" title="Flugdaten für ein manuelles PIREP-Formular kopieren">Daten kopieren</button>
        <button class="btn primary" id="btnNew" style="display:none" title="Neuen Flug aufzeichnen">Neuer Flug</button>
      </span>
    </h2>
    <div id="routeCard" class="routecard">
      <div class="rc-row"><span class="rc-tag">DEP</span><b id="rcDep"></b><span id="rcSid" class="rc-proc"></span></div>
      <div id="rcWpts" class="rc-wpts"></div>
      <div class="rc-row"><span class="rc-tag">ARR</span><b id="rcArr"></b><span id="rcStar" class="rc-proc"></span></div>
      <div id="rcSrc" class="rc-src"></div>
    </div>
    <div id="events"><div class="empty">Noch keine Einträge – Aerofly starten und losrollen.</div></div>
    <div id="landing" class="landing">
      <div class="row"><span class="sub">LANDUNG</span><span id="ldgApt" class="sub"></span></div>
      <div class="row"><span id="ldgRate" class="big num">–</span><span id="ldgRating" class="big">–</span></div>
      <div id="ldgGs" class="sub num"></div>
      <div id="ldgMore" class="sub num" style="margin-top:6px;line-height:1.6"></div>
      <div id="ldgOps" class="ops"></div>
      <div id="ldgRwy" class="rwy"></div>
    </div>
    <div class="footer">
      <div><label>Phase</label><b id="phase">–</b></div>
      <div><label>Next WPT</label><b id="next">–</b></div>
      <div><label>ETA</label><b id="eta" class="num">–</b></div>
    </div>
  </aside>
</div>

<div id="overlay" class="overlay">
  <div class="sheet">
    <h3>Einstellungen <button class="btn" id="btnClose">Schließen</button></h3>
    <div class="field" id="updField" style="display:none">
      <label>Update</label>
      <div class="hint" id="updText" style="color:var(--text)"></div>
      <div class="row" style="margin-top:10px"><button class="btn primary" id="btnUpdate">Herunterladen</button></div>
      <hr>
    </div>
    <div class="field">
      <label>Sprache · Language</label>
      <div class="row"><select id="setLang">
        <option value="auto">Automatisch (Systemsprache)</option>
        <option value="de">Deutsch</option>
        <option value="en">English</option>
      </select></div>
    </div>
    <hr>
    <div class="field">
      <label>SimBrief-Benutzer oder Pilot-ID</label>
      <div class="row"><input type="text" id="setSb" placeholder="z. B. meinname" autocomplete="off" spellcheck="false">
        <button class="btn primary" id="btnSbLoad">Plan laden</button></div>
      <label class="check"><input type="checkbox" id="setSbAuto"> Beim Start automatisch laden</label>
      <div class="hint" id="sbHint">Lädt den zuletzt in SimBrief erzeugten Flugplan.</div>
      <div class="hint">Ohne Haken startet Flarelog ohne Plan. Ein neu geladener Plan ersetzt den alten.</div>
      <div class="row" style="margin-top:10px"><button class="btn" id="btnSbClear">Plan verwerfen</button></div>
    </div>
    <hr>
    <div class="field">
      <label>Zeit und Wetter in Aerofly</label>
      <div class="conds">
        <div class="cond"><span>Uhrzeit</span>
          <div class="seg" id="segTime"><button data-v="0">Aerofly</button><button data-v="1">Real</button></div></div>
        <div class="cond"><span>Wetter</span>
          <div class="seg" id="segWx"><button data-v="0">Aerofly</button><button data-v="1">Real (Departure)</button></div></div>
        <div class="cond" id="wxIcaoRow" style="display:none"><span>Departure</span>
          <input type="text" id="wxIcao" maxlength="6" placeholder="ICAO" autocomplete="off" spellcheck="false"></div>
        <div class="cinfo" id="wxAuto"></div>
        <div class="cstat" id="condStatus"></div>
        <div class="cinfo">Wird beim Start von Aerofly übernommen – während des Flugs kann Flarelog Zeit und Wetter nicht ändern.</div>
      </div>
    </div>
    <hr>
    <div class="field">
      <label>Kabinenansagen</label>
      <label class="check"><input type="checkbox" id="setCabin"> Kabinenansagen einschalten</label>
      <div class="row" style="margin-top:10px;align-items:center"><span class="hint" style="margin:0;white-space:nowrap">Kabinenbesatzung</span>
        <select id="setPack"><option value="">Standard</option></select></div>
      <div class="hint" id="packInfo" style="word-break:normal"></div>
      <div class="cuegrid" id="cueModes"></div>
      <div class="hint" style="word-break:normal">Auf Knopfdruck: Du wählst die Ansage selbst über „Ansagen“ unten links auf der
        Karte – wie am PA-Panel im Cockpit. Automatisch: Flarelog spielt sie in der passenden Flugphase. Aus: nie.</div>
      <div class="row" style="margin-top:10px"><button class="btn" id="btnCabinTest">Ansage testen</button>
        <button class="btn" id="btnSoundFolder">Sound-Ordner öffnen</button>
        <button class="btn" id="btnSoundRestore">Standard wiederherstellen</button></div>
      <div class="hint" style="word-break:normal">Begrüßung, Sicherheitseinweisung, Steig-, Reise- und Sinkflug, nach der Landung.
        Alle Ansagen – das Standard-Pack und die 16 Kabinenbesatzungen aus aller Welt – hat AeRodri
        (<a href="https://www.youtube.com/@RealFlightOpsOfficial" target="_blank" rel="noopener">RealFlightOps</a>) für Flarelog
        aufgenommen und bearbeitet. Vielen Dank!</div>
      <div class="row" style="margin-top:10px;align-items:center"><span class="hint" style="margin:0;white-space:nowrap">Lautstärke</span>
        <input type="range" id="setCabinVol" min="0" max="100" step="5" style="flex:1"><span class="hint" id="setCabinVolVal" style="margin:0;min-width:40px;text-align:right"></span></div>
      <div class="hint" style="word-break:normal">Abgespielt wird nur aus dem Sound-Ordner (Dokumente/Flarelog/Sounds). Wählst du eine
        Kabinenbesatzung, kopiert Flarelog ihre sieben Ansagen dorthin und ersetzt die vorhandenen – auch eigene Dateien.
        „Standard“ bzw. „Standard wiederherstellen“ kopiert die mitgelieferten Ansagen zurück. Heruntergeladene Besatzungen
        bleiben als Archiv in Sounds/Packs und müssen nicht erneut geladen werden. Eigene Ansagen: eine Datei im
        Sound-Ordner durch eine eigene mit genau demselben Namen ersetzen.</div>
      <div class="hint" id="setSoundFolder"></div>
    </div>
    <hr>
    <div class="field">
      <label>Landeansage</label>
      <label class="check"><input type="checkbox" id="setVoice"> „Touchdown with minus … feet per minute“ ansagen</label>
      <div class="row" style="margin-top:10px"><button class="btn" id="btnVoiceTest">Stimme testen</button></div>
    </div>
    <hr>
    <div class="field">
      <label>Flugaufzeichnung</label>
      <label class="check"><input type="checkbox" id="setManualStart"> Aufzeichnung erst mit „Start“ beginnen</label>
      <label class="check"><input type="checkbox" id="setAutoFinish"> Flug bei Block on automatisch beenden</label>
      <div class="hint" style="word-break:normal">Mit „Start“ beginnt die Aufzeichnung erst, wenn du im Flight Log auf Start klickst – auch die
        Begrüßung kommt dann erst. Ohne automatisches Beenden läuft der Flug nach Block on weiter, bis du auf „Beenden“ klickst.</div>
    </div>
    <hr>
    <div class="field">
      <label>Flugberichte</label>
      <div class="row"><input type="text" id="setFolderPath" autocomplete="off" spellcheck="false"></div>
      <label class="check"><input type="checkbox" id="setFolderMove" checked> Vorhandene Berichte in den neuen Ordner verschieben</label>
      <div class="row" style="margin-top:10px"><button class="btn primary" id="btnFolderApply">Übernehmen</button>
        <button class="btn" id="btnFolderDefault">Standard</button>
        <button class="btn" id="btnFolder">Ordner öffnen</button></div>
      <div class="hint" style="word-break:normal">Hier speichert Flarelog jeden Flug – das Logbuch zeigt die Flüge aus diesem Ordner.
        Vollständigen Pfad eintragen, z. B. auch einen Cloud-Ordner.</div>
      <div class="hint" id="setFolder"></div>
    </div>
    <hr>
    <div class="field">
      <label>Aerofly und Über Flarelog</label>
      <div class="hint" id="setUdp"></div>
      <div class="hint" id="setVersion" style="margin-top:8px"></div>
      <div class="row" style="margin-top:10px"><button class="btn" id="btnNews">Was ist neu?</button>
        <button class="btn" id="btnSetup">Einrichtung prüfen</button>
        <button class="btn" id="btnSupport">Support-Paket speichern</button></div>
      <div class="hint" style="word-break:normal">„Support-Paket speichern“ packt Protokoll, Einstellungen (ohne API-Schlüssel) und die letzten
        drei Flugberichte in eine ZIP-Datei unter Dokumente/Flarelog/Support – zum Anhängen bei Fragen oder Fehlern.</div>
    </div>
    <div class="field" id="quitField" style="display:none">
      <hr>
      <label>Programm</label>
      <div class="hint">Beendet Flarelog. Ein laufender Flug wird vorher als Teilbericht gespeichert.</div>
      <div class="row" style="margin-top:10px"><button class="btn warn" id="btnQuit">Flarelog beenden</button></div>
    </div>
  </div>
</div>
<div id="airlineOverlay" class="overlay">
  <div class="sheet">
    <h3><span id="alTitle">Airline</span> <button class="btn" id="btnAirlineClose">Schließen</button></h3>
    <div class="field">
      <label>Webseite der Airline (phpVMS 7)</label>
      <div class="row"><input type="text" id="alUrl" placeholder="https://www.deine-va.de" autocomplete="off" spellcheck="false"></div>
    </div>
    <div class="field">
      <label>Persönlicher API-Schlüssel</label>
      <div class="row"><input type="password" id="alKey" placeholder="aus dem Airline-Profil einfügen" autocomplete="off"></div>
      <div class="hint" id="alKeyHint">Wird verschlüsselt auf diesem Computer gespeichert und nur an die Airline gesendet.</div>
    </div>
    <div class="row"><button class="btn primary" id="btnAlConnect">Verbinden &amp; Buchungen laden</button></div>
    <label class="check" style="margin-top:12px"><input type="checkbox" id="alLive"> Live-Tracking: Flug ab dem Losrollen an die Airline melden</label>
    <div class="hint">Der Flug erscheint dann während des Flugs auf der Live-Karte der Airline. Dafür braucht es eine Buchung
      oder einen SimBrief-Plan (Ziel, Flugnummer) und ein bestimmbares Flugzeug.</div>
    <div class="hint" id="alLiveInfo"></div>
    <div class="hint" id="alPilot" style="margin-top:12px"></div>
    <hr>
    <div class="field">
      <label style="display:flex;align-items:center">Gebuchte Flüge <span style="margin-left:auto"><button class="btn" id="btnAlRefresh">Aktualisieren</button></span></label>
      <div class="hint" id="alUpdated"></div>
      <div id="alBookings" class="bookings"></div>
      <div class="hint" style="margin-top:10px">Flug anklicken, um ihn für die Aufzeichnung zu verwenden. Nach der Landung
        erscheint im Flight Log „An Airline senden“ – gesendet wird erst, wenn du es dort bestätigst.
        Ohne Buchung wird der Flug als freier Flug eingereicht, sofern die Airline das erlaubt.</div>
    </div>
  </div>
</div>
<div id="submitOverlay" class="overlay">
  <div class="sheet">
    <h3>PIREP einreichen <button class="btn" id="btnSubmitClose">Schließen</button></h3>
    <div class="sum">
      <div><label>Flug</label><b id="suFlight">–</b></div>
      <div><label>Strecke</label><b id="suRoute">–</b></div>
      <div><label>Blockzeit</label><b id="suBlock" class="num">–</b></div>
      <div><label>Flugzeit</label><b id="suAir" class="num">–</b></div>
      <div><label>Landerate</label><b id="suRate" class="num">–</b></div>
      <div><label>Gelandet in</label><b id="suLanded">–</b></div>
    </div>
    <div id="suWarn" class="warnbox" style="display:none"></div>
    <div class="field" id="suFreeField" style="display:none">
      <label>Flugnummer (freier Flug ohne Buchung)</label>
      <div class="row"><input type="text" id="suFlightNo" placeholder="z. B. 1022" autocomplete="off" spellcheck="false"></div>
      <div class="hint">Wird mit deiner Airline eingereicht. Manche Airlines erlauben nur gebuchte Flüge – dann kommt eine Meldung.</div>
    </div>
    <div id="suCheck" class="hint" style="margin:-6px 0 14px"></div>
    <div class="field">
      <label>Flugzeug (Airline-Flotte)</label>
      <div class="row"><select id="suAircraft"><option value="">Flotte wird geladen …</option></select></div>
      <div class="hint">Oben stehen Flugzeuge am Abflugort und passend zum SimBrief-Typ.</div>
      <div class="row" style="margin-top:8px"><input type="text" id="suReg" placeholder="oder Kennzeichen eingeben, z. B. D-EABC" autocomplete="off" spellcheck="false"></div>
      <div class="hint" id="suFleetInfo"></div>
    </div>
    <div class="field">
      <label>Bemerkung (optional)</label>
      <div class="row"><textarea id="suNotes" placeholder="z. B. Testflug mit Flarelog"></textarea></div>
    </div>
    <div class="hint" style="margin-bottom:12px">Gesendet werden: Flugnummer, Flughäfen, Flugzeug, Block- und Flugzeit, geflogene Strecke,
      Landerate, Route und die aufgezeichneten Positionen (alle 10 s). Treibstoff kann Aerofly nicht liefern.</div>
    <div class="row"><button class="btn primary" id="btnSubmitSend">Jetzt einreichen</button></div>
  </div>
</div>
<div id="weatherOverlay" class="overlay">
  <div class="sheet">
    <h3>Wetter <button class="btn" id="btnWxClose">Schließen</button></h3>
    <div class="field">
      <label>Flugplatz (ICAO)</label>
      <div class="row"><input type="text" id="wxStation" maxlength="6" placeholder="z. B. EDDF" autocomplete="off" spellcheck="false"
        style="text-transform:uppercase"><button class="btn primary" id="btnWxFetch">Abrufen</button></div>
      <div class="row" id="wxChips" style="margin-top:8px;gap:6px"></div>
    </div>
    <div id="wxResult" style="display:none">
      <div class="field">
        <label>METAR <span id="wxName" style="text-transform:none;letter-spacing:0;color:var(--dim)"></span></label>
        <pre class="wxraw" id="wxMetar"></pre>
        <div class="hint" id="wxSummary"></div>
      </div>
      <div class="field">
        <label>TAF</label>
        <pre class="wxraw" id="wxTaf"></pre>
      </div>
      <div class="hint" id="wxFetched"></div>
    </div>
    <div class="hint" style="margin-top:12px">Quelle: Aviation Weather Center (aviationweather.gov). Nur zur Information für die Simulation.</div>
  </div>
</div>
<div id="logbookOverlay" class="overlay">
  <div class="sheet lb" id="lbList">
    <h3>Logbuch <button class="btn" id="btnLbClose">Schließen</button></h3>
    <div class="lb-totals">
      <div><label>Flüge</label><b id="lbFlights" class="num">–</b></div>
      <div><label>Flugzeit</label><b id="lbAir" class="num">–</b><small id="lbAirN"></small></div>
      <div><label>Blockzeit</label><b id="lbBlock" class="num">–</b><small id="lbBlockN"></small></div>
      <div><label>Distanz</label><b id="lbDist" class="num">–</b></div>
      <div><label>Flughäfen</label><b id="lbApts" class="num">–</b></div>
      <div><label>Ø Landerate</label><b id="lbRate" class="num">–</b></div>
    </div>
    <div class="field">
      <div class="row"><input type="text" id="lbFilter" placeholder="Suchen: ICAO, Flugnummer, Flugzeug" autocomplete="off" spellcheck="false"></div>
      <div class="hint" id="lbCount"></div>
    </div>
    <div id="lbRows" class="bookings"></div>
    <div class="hint" style="margin-top:14px;word-break:normal">Das Logbuch zeigt alle Flugberichte aus dem Berichtsordner – ganz ohne Airline oder Konto.
      Ein gelöschter Bericht verschwindet auch hier.</div>
  </div>
  <div class="lb-detail" id="lbDetail" style="display:none">
    <div class="lb-head">
      <button class="btn" id="btnLbBack">← Alle Flüge</button>
      <b id="lbdTitle"></b>
      <span id="lbdDate" class="lb-sub"></span>
      <span class="spacer"></span>
      <button class="btn" id="btnLbShare">Bild teilen</button>
      <button class="btn warn" id="btnLbDelete">Flug löschen</button>
      <button class="btn" id="btnLbClose2">Schließen</button>
    </div>
    <div class="lb-body">
      <div id="lbMap">
        <button class="btn map3dbtn" id="btn3d" title="Flugweg in 3D">3D</button>
        <div class="lb3d" id="lb3d">
          <div id="lb3dMap"></div>
          <div class="lb3dmsg" id="lb3dMsg"></div>
          <div class="lb3dbar" id="lb3dBar">
            <button class="btn" id="btn3dSat">Satellit</button>
            <button class="btn" id="btn3dTerrain">Gelände</button>
            <span>Höhe</span>
            <button class="btn" data-ex="1">×1</button><button class="btn" data-ex="3">×3</button><button class="btn" data-ex="10">×10</button>
            <span id="lb3dHint">Rechte Maustaste: drehen und kippen</span>
          </div>
        </div>
      </div>
      <div class="lb-side">
        <div class="sum" id="lbdSum"></div>
        <div id="lbdOps"></div>
        <div id="lbdRoute" class="hint" style="margin:-8px 0 14px;word-break:normal"></div>
        <div class="field"><label>Ablauf</label><div id="lbdPhases"></div></div>
        <div id="lbdNotes"></div>
      </div>
    </div>
  </div>
</div>
<div id="newsOverlay" class="overlay">
  <div class="sheet news">
    <h3>Was ist neu? <button class="btn" id="btnNewsClose">Schließen</button></h3>
    <div id="newsBody"></div>
  </div>
</div>
<div id="askBox" class="askbox"><div class="askcard" role="dialog" aria-modal="true">
  <div class="asktitle">Flarelog</div>
  <div id="askText" class="asktext"></div>
  <div class="askbtns"><button class="btn" id="askNo">Abbrechen</button><button class="btn primary" id="askYes">OK</button></div>
</div></div>
<div id="snack" class="snack"></div>

<script>
const $ = id => document.getElementById(id);
// Sprache: Texte stehen auf Deutsch im Code, EN übersetzt sie (Schlüssel = deutscher Text, Platzhalter {0}, {1}).
let LANG = 'de';
const EN = {
"Satellit": "Satellite",
"Gelände": "Terrain",
"Rechte Maustaste: drehen und kippen": "Right mouse button: rotate and tilt",
"Flugweg in 3D": "Flight path in 3D",
"3D-Ansicht wird geladen …": "Loading 3D view …",
"Die 3D-Ansicht braucht eine Internetverbindung (Karten- und 3D-Bibliothek).": "The 3D view needs an internet connection (map and 3D library).",
"Für diesen Flug gibt es keinen Flugweg.": "There is no flight path for this flight.",
"Die 3D-Ansicht konnte nicht gestartet werden (Grafik/WebGL nicht verfügbar).": "The 3D view could not be started (graphics/WebGL not available).",
"Anflug": "Approach",
"Bild teilen": "Share image",
"Bild gespeichert.": "Image saved.",
"Bild gespeichert und in die Zwischenablage kopiert.": "Image saved and copied to the clipboard.",
"Gleitpfad": "Glide path",
"auf dem Pfad": "on the path",
"{0} ft zu hoch": "{0} ft high",
"{0} ft zu tief": "{0} ft low",
"Soll": "Target",
"Ist": "Actual",
"Sinkrate für Pfad": "Sink rate for path",
"Begrüßung": "Welcome on board",
"Sicherheitseinweisung": "Safety briefing",
"Steigflug-Ansage": "Climb announcement",
"Reiseflughöhe": "Cruise altitude",
"Sinkflug-Ansage": "Descent announcement",
"Nach der Landung": "After landing",
"auto": "auto",
"Ansage stoppen": "Stop announcement",
"Auf Knopfdruck": "On demand",
"Automatisch": "Automatic",
"Aus": "Off",
"Ansagen": "Announcements",
"Auf Knopfdruck: Du wählst die Ansage selbst über „Ansagen“ unten links auf der Karte – wie am PA-Panel im Cockpit. Automatisch: Flarelog spielt sie in der passenden Flugphase. Aus: nie.": "On demand: you pick the announcement yourself via “Announcements” at the bottom left of the map – like the PA panel in the cockpit. Automatic: Flarelog plays it in the matching flight phase. Off: never.",
"Wetter: METAR und TAF": "Weather: METAR and TAF",
"Airline (Buchungen)": "Airline (bookings)",
"Berichtsordner öffnen": "Open report folder",
"Einstellungen": "Settings",
"Warte auf Aerofly …": "Waiting for Aerofly …",
"In Aerofly gewähltes Flugzeug": "Aircraft selected in Aerofly",
"Update verfügbar": "Update available",
"Bereit": "Ready",
"Buchung": "Booking",
"Der Flug wird live an die Airline gesendet": "The flight is sent live to the airline",
"Höhe": "Altitude",
"Vertikal": "Vertical",
"Kurs (rw)": "Heading (T)",
"Kurs (mw)": "Heading (M)",
"Simulator pausiert": "Simulator paused",
"Flugzeug folgen": "Follow aircraft",
"Aufzeichnung beenden und Bericht speichern": "Stop recording and save the report",
"Beenden": "Finish",
"Flug als PIREP an die Airline senden": "Send the flight to the airline as a PIREP",
"An Airline senden": "Send to airline",
"PIREP auf der Airline-Webseite ansehen": "View the PIREP on the airline website",
"Flugdaten für ein manuelles PIREP-Formular kopieren": "Copy flight data for a manual PIREP form",
"Daten kopieren": "Copy data",
"Neuen Flug aufzeichnen": "Record a new flight",
"Neuer Flug": "New flight",
"Uhrzeit": "Time",
"Wetter": "Weather",
"Wird beim Start von Aerofly übernommen – während des Flugs kann Flarelog Zeit und Wetter nicht ändern.": "Applied when Aerofly starts – Flarelog cannot change time and weather during a flight.",
"Noch keine Einträge – Aerofly starten und losrollen.": "No entries yet – start Aerofly and taxi out.",
"LANDUNG": "LANDING",
"Schließen": "Close",
"Sprache · Language": "Language · Sprache",
"Automatisch (Systemsprache)": "Automatic (system language)",
"SimBrief-Benutzer oder Pilot-ID": "SimBrief username or pilot ID",
"z. B. meinname": "e.g. myname",
"Plan laden": "Load plan",
"Beim Start automatisch laden": "Load automatically on start",
"Lädt den zuletzt in SimBrief erzeugten Flugplan.": "Loads the flight plan you last generated in SimBrief.",
"Landeansage": "Landing callout",
"„Touchdown with minus … feet per minute“ ansagen": "Announce “Touchdown with minus … feet per minute”",
"Stimme testen": "Test voice",
"Was ist neu?": "What's new?",
"Sound-Ordner öffnen": "Open sound folder",
"Standard wiederherstellen": "Restore defaults",
"Alle Ansagen auf die mitgelieferten zurücksetzen? Eigene Dateien gleichen Namens werden ersetzt.": "Reset all announcements to the built-in ones? Your own files with the same names will be replaced.",
"Alle Ansagen liegen als WAV-Dateien in diesem Ordner. Eine Datei durch eine eigene mit genau demselben Namen ersetzen – „Standard wiederherstellen“ holt die Originale zurück.": "All announcements are WAV files in this folder. Replace a file with your own one of exactly the same name – “Restore defaults” brings back the originals.",
"Plan verwerfen": "Discard plan",
"Geladenen SimBrief-Plan verwerfen?": "Discard the loaded SimBrief plan?",
"Ohne Haken startet Flarelog ohne Plan. Ein neu geladener Plan ersetzt den alten.": "Without the tick Flarelog starts without a plan. A newly loaded plan replaces the old one.",
"Aerofly und Über Flarelog": "Aerofly and about Flarelog",
"Zeit und Wetter in Aerofly": "Time and weather in Aerofly",
"Herunterladen": "Download",
"Version {0} ist verfügbar.": "Version {0} is available.",
"Logbuch: alle bisherigen Flüge": "Logbook: all your flights",
"Logbuch": "Logbook",
"Flüge": "Flights",
"Flughäfen": "Airports",
"Ø Landerate": "Ø landing",
"Distanz": "Distance",
"Suchen: ICAO, Flugnummer, Flugzeug": "Search: ICAO, flight number, aircraft",
"Das Logbuch zeigt alle Flugberichte aus dem Berichtsordner – ganz ohne Airline oder Konto. Ein gelöschter Bericht verschwindet auch hier.": "The logbook shows all flight reports from the report folder – no airline or account needed. A deleted report disappears here too.",
"← Alle Flüge": "← All flights",
"Noch keine Flüge. Nach jedem Flug erscheint er hier von selbst.": "No flights yet. Every flight appears here automatically.",
"Kein Flug passt zur Suche.": "No flight matches the search.",
"Teilbericht": "partial",
"Flugzeit {0}": "air time {0}",
"Abflug": "Departure",
"Ziel": "Destination",
"Max. Höhe": "Max. altitude",
"Bahnen": "Runways",
"Bewertung": "Rating",
"Durchstarten": "Go-arounds",
"Hinweise": "Notes",
"Flug löschen": "Delete flight",
"Flarelog einrichten": "Set up Flarelog",
"Ausblenden": "Hide",
"Aerofly FS 4 läuft": "Aerofly FS 4 is running",
"Flugdaten kommen an": "Flight data is arriving",
"Aerofly FS 4 starten und einen Flug laden – das Flugzeug steht am Gate oder auf der Bahn.": "Start Aerofly FS 4 and load a flight – the aircraft is at the gate or on the runway.",
"In Aerofly: Hauptmenü → Einstellungen → Sonstiges (Miscellaneous).": "In Aerofly: main menu → Settings → Miscellaneous.",
"„Sende Fluginformation an IP-Adresse“ (Broadcast flight info to IP address) einschalten.": "Turn on “Broadcast flight info to IP address”.",
"Als IP-Adresse": "Enter",
"und als Port": "as IP address and",
"eintragen.": "as port.",
"Windows: Fragt die Firewall nach Flarelog, auf „Zulassen“ klicken.": "Windows: if the firewall asks about Flarelog, click “Allow”.",
"Sobald Daten ankommen, wird der Punkt grün und dieses Fenster schließt sich von selbst. Später wieder zu finden unter Einstellungen → Aerofly und Über Flarelog → „Einrichtung prüfen“.": "As soon as data arrives, the dot turns green and this window closes by itself. You can find it again under Settings → Aerofly and about Flarelog → “Check setup”.",
"Einrichtung prüfen": "Check setup",
"Support-Paket speichern": "Save support package",
"„Support-Paket speichern“ packt Protokoll, Einstellungen (ohne API-Schlüssel) und die letzten drei Flugberichte in eine ZIP-Datei unter Dokumente/Flarelog/Support – zum Anhängen bei Fragen oder Fehlern.": "“Save support package” puts the log, the settings (without API key) and the last three flight reports into a ZIP file in Documents/Flarelog/Support – to attach when you have a question or found a bug.",
"{0} von {1} Flügen": "{0} of {1} flights",
"Lautstärke": "Volume",
"Abgespielt wird nur aus dem Sound-Ordner (Dokumente/Flarelog/Sounds). Wählst du eine Kabinenbesatzung, kopiert Flarelog ihre sieben Ansagen dorthin und ersetzt die vorhandenen – auch eigene Dateien. „Standard“ bzw. „Standard wiederherstellen“ kopiert die mitgelieferten Ansagen zurück. Heruntergeladene Besatzungen bleiben als Archiv in Sounds/Packs und müssen nicht erneut geladen werden. Eigene Ansagen: eine Datei im Sound-Ordner durch eine eigene mit genau demselben Namen ersetzen.": "Announcements are played only from the sound folder (Documents/Flarelog/Sounds). When you choose a cabin crew, Flarelog copies its seven announcements there and replaces the existing ones – your own files too. “Default” or “Restore defaults” copies the built-in announcements back. Downloaded crews stay as an archive in Sounds/Packs and don't need to be downloaded again. Own announcements: replace a file in the sound folder with your own of exactly the same name.",
"Kabinenbesatzung": "Cabin crew",
"Standard (AeRodri 1.1)": "Default (AeRodri 1.1)",
"herunterladen": "download",
"Zusätzliche Besatzungen erscheinen hier, sobald eine Internetverbindung besteht.": "Additional crews appear here once you are online.",
"„{0}“ wird heruntergeladen …": "Downloading “{0}” …",
"Begrüßung, Sicherheitseinweisung, Steig-, Reise- und Sinkflug, nach der Landung. Alle Ansagen – das Standard-Pack und die 16 Kabinenbesatzungen aus aller Welt – hat AeRodri (": "Welcome, safety briefing, climb, cruise, descent and after landing. All announcements – the default pack and the 16 cabin crews from around the world – were recorded and produced for Flarelog by AeRodri (",
") für Flarelog aufgenommen und bearbeitet. Vielen Dank!": "). Thank you!",
"Aufzeichnung jetzt beginnen": "Start recording now",
"Start": "Start",
"Flugaufzeichnung": "Flight recording",
"Aufzeichnung erst mit „Start“ beginnen": "Start recording only with “Start”",
"Flug bei Block on automatisch beenden": "Finish the flight automatically at block on",
"Mit „Start“ beginnt die Aufzeichnung erst, wenn du im Flight Log auf Start klickst – auch die Begrüßung kommt dann erst. Ohne automatisches Beenden läuft der Flug nach Block on weiter, bis du auf „Beenden“ klickst.": "With “Start”, recording only begins when you click Start in the flight log – the welcome announcement too. Without automatic finish, the flight stays open after block on until you click “Finish”.",
"Bereit – mit „Start“ beginnt die Aufzeichnung.": "Ready – recording begins with “Start”.",
"Vorhandene Berichte in den neuen Ordner verschieben": "Move existing reports to the new folder",
"Übernehmen": "Apply",
"Standard": "Default",
"Hier speichert Flarelog jeden Flug – das Logbuch zeigt die Flüge aus diesem Ordner. Vollständigen Pfad eintragen, z. B. auch einen Cloud-Ordner.": "Flarelog saves every flight here – the logbook shows the flights from this folder. Enter a full path, a cloud folder works too.",
"Abbrechen": "Cancel",
"Verwerfen": "Discard",
"Zurücksetzen": "Reset",
"Senden": "Send",
"Löschen": "Delete",
"Diesen Flug endgültig löschen? Der Bericht wird aus dem Berichtsordner entfernt.": "Delete this flight permanently? The report will be removed from the report folder.",
"aus {0} Flügen": "from {0} flights",
"sehr weich": "very soft",
"gut": "good",
"fest": "firm",
"hart": "hard",
"sehr hart": "very hard",
"Ablauf": "Flight log",
"Version {0} ist verfügbar – Details unter Einstellungen.": "Version {0} is available – details under Settings.",
"Kabinenansagen": "Cabin announcements",
"Kabinenansagen einschalten": "Enable cabin announcements",
"Ansage testen": "Test announcement",
"Begrüßung, Sicherheitseinweisung, Steig-, Reise- und Sinkflug, nach der Landung. Soundpack von AeRodri (RealFlightOps).": "Welcome, safety briefing, climb, cruise and descent, after landing. Soundpack by AeRodri (RealFlightOps).",
"Flugberichte": "Flight reports",
"Ordner öffnen": "Open folder",
"Über": "About",
"Programm": "Program",
"Beendet Flarelog. Ein laufender Flug wird vorher als Teilbericht gespeichert.": "Quits Flarelog. A flight in progress is saved as a partial report first.",
"Flarelog beenden": "Quit Flarelog",
"Webseite der Airline (phpVMS 7)": "Airline website (phpVMS 7)",
"https://www.deine-va.de": "https://www.your-va.com",
"Persönlicher API-Schlüssel": "Personal API key",
"aus dem Airline-Profil einfügen": "paste from your airline profile",
"Wird verschlüsselt auf diesem Computer gespeichert und nur an die Airline gesendet.": "Stored encrypted on this computer and only sent to the airline.",
"Verbinden & Buchungen laden": "Connect & load bookings",
"Live-Tracking: Flug ab dem Losrollen an die Airline melden": "Live tracking: report the flight to the airline from taxi-out",
"Der Flug erscheint dann während des Flugs auf der Live-Karte der Airline. Dafür braucht es eine Buchung oder einen SimBrief-Plan (Ziel, Flugnummer) und ein bestimmbares Flugzeug.": "The flight then appears on the airline's live map while you fly. This needs a booking or a SimBrief plan (destination, flight number) and an identifiable aircraft.",
"Gebuchte Flüge": "Booked flights",
"Aktualisieren": "Refresh",
"Flug anklicken, um ihn für die Aufzeichnung zu verwenden. Nach der Landung erscheint im Flight Log „An Airline senden“ – gesendet wird erst, wenn du es dort bestätigst. Ohne Buchung wird der Flug als freier Flug eingereicht, sofern die Airline das erlaubt.": "Click a flight to use it for recording. After landing, “Send to airline” appears in the flight log – nothing is sent until you confirm it there. Without a booking the flight is submitted as a free flight, if the airline allows it.",
"PIREP einreichen": "Submit PIREP",
"Flug": "Flight",
"Strecke": "Route",
"Blockzeit": "Block time",
"Flugzeit": "Air time",
"Landerate": "Landing rate",
"Gelandet in": "Landed at",
"Flugnummer (freier Flug ohne Buchung)": "Flight number (free flight without booking)",
"z. B. 1022": "e.g. 1022",
"Wird mit deiner Airline eingereicht. Manche Airlines erlauben nur gebuchte Flüge – dann kommt eine Meldung.": "Submitted with your airline. Some airlines only allow booked flights – you will get a message in that case.",
"Flugzeug (Airline-Flotte)": "Aircraft (airline fleet)",
"Flotte wird geladen …": "Loading fleet …",
"Oben stehen Flugzeuge am Abflugort und passend zum SimBrief-Typ.": "Aircraft at the departure airport and matching the SimBrief type are listed first.",
"oder Kennzeichen eingeben, z. B. D-EABC": "or enter a registration, e.g. G-ABCD",
"Bemerkung (optional)": "Remarks (optional)",
"z. B. Testflug mit Flarelog": "e.g. test flight with Flarelog",
"Gesendet werden: Flugnummer, Flughäfen, Flugzeug, Block- und Flugzeit, geflogene Strecke, Landerate, Route und die aufgezeichneten Positionen (alle 10 s). Treibstoff kann Aerofly nicht liefern.": "Sent: flight number, airports, aircraft, block and air time, distance flown, landing rate, route and the recorded positions (every 10 s). Aerofly cannot provide fuel.",
"Jetzt einreichen": "Submit now",
"Flugplatz (ICAO)": "Airport (ICAO)",
"z. B. EDDF": "e.g. EGLL",
"Abrufen": "Fetch",
"Quelle: Aviation Weather Center (aviationweather.gov). Nur zur Information für die Simulation.": "Source: Aviation Weather Center (aviationweather.gov). For simulation use only.",
"Keine Verbindung zu Flarelog": "No connection to Flarelog",
"Flarelog {0} · ACARS für Aerofly FS 4 – Daten: OurAirports (gemeinfrei), OpenStreetMap-Mitwirkende, SimBrief.": "Flarelog {0} · ACARS for Aerofly FS 4 – data: OurAirports (public domain), OpenStreetMap contributors, SimBrief.",
"Empfang auf UDP-Port {0}. In Aerofly: Sonstige Einstellungen → „Sende Fluginformation an IP Addresse“ an, Broadcast IP 127.0.0.1, Port {0}.": "Listening on UDP port {0}. In Aerofly: Miscellaneous settings → “Broadcast flight info to IP address” on, broadcast IP 127.0.0.1, port {0}.",
"Flarelog beenden?": "Quit Flarelog?",
"Flarelog wurde beendet. Dieses Fenster kann geschlossen werden.": "Flarelog has quit. You can close this window.",
"Aufzeichnung beenden und Bericht jetzt speichern?": "Stop recording and save the report now?",
"kein METAR verfügbar": "no METAR available",
"Für Aerofly: {0}": "For Aerofly: {0}",
"kein TAF verfügbar (nicht jeder Platz hat einen)": "no TAF available (not every airport has one)",
"Abgerufen um {0} Uhr": "Retrieved at {0}",
"Kopieren nicht möglich": "Copying not possible",
"Ein Schlüssel ist gespeichert. Nur ausfüllen, um ihn zu ersetzen.": "A key is stored. Only fill in to replace it.",
"Angemeldet als {0}": "Signed in as {0}",
"aktuell in {0}": "currently at {0}",
"Stand {0} UTC": "As of {0} UTC",
"Keine gebuchten Flüge. Auf der Webseite einen Flug buchen und „Aktualisieren“ klicken.": "No booked flights. Book a flight on the website and click “Refresh”.",
"Freier Flug": "Free flight",
"Gelandet in {0}, gebucht war {1}.": "Landed at {0}, booked was {1}.",
"Flugzeug prüfen: ": "Check aircraft: ",
"Wird gesendet …": "Sending …",
"Antwort der Airline: {0}": "Airline response: {0}",
"(aus der Buchung)": "(from the booking)",
"Keine Flugzeuge in der Liste – Kennzeichen eingeben": "No aircraft in the list – enter a registration",
"Bitte ein Flugzeug auswählen oder ein Kennzeichen eingeben.": "Please select an aircraft or enter a registration.",
"PIREP jetzt an die Airline senden?": "Send the PIREP to the airline now?",
"Verbunden mit {0}": "Connected to {0}",
"Keine Daten – Aerofly mit „Sende Fluginformation an IP“?": "No data – is “Broadcast flight info to IP” enabled in Aerofly?",
"Nächster Flug: {0}": "Next flight: {0}",
"Version {0} verfügbar": "Version {0} available",
"Beendet": "Finished",
"In Aerofly gewählt: {0}": "Selected in Aerofly: {0}",
"Wetter von {0}. SimBrief-Plan und Buchung haben Vorrang vor der Eingabe.": "Weather from {0}. SimBrief plan and booking take precedence over the entry.",
"Kein Abflugplatz bekannt – bitte ICAO eintragen.": "No departure airport known – please enter ICAO.",
"direkt": "direct",
"Plan aus SimBrief": "Plan from SimBrief",
"Buchung {0}": "Booking {0}",
"Live an die Airline": "Live to the airline",
"Pause": "Pause",
"bei {0} kt Groundspeed": "at {0} kt groundspeed",
"Endanflug": "Final approach",
"Bahn {0}": "Runway {0}",
"(Start {0})": "(takeoff {0})",
"Zeitraffer bis {0}×": "Sim rate up to {0}×",
"Flugbetrieb": "Flight operations",
"auf der Mittellinie": "on the centreline",
"rechts": "right",
"links": "left",
"Rest {0} m": "{0} m left",
"Landung auf Bahn {0}": "Landing on runway {0}",
"Aufsetzpunkt": "Touchdown",
"{0} m hinter der Schwelle": "{0} m past the threshold",
"Zone": "zone",
"Mittellinie": "Centreline",
"Über Schwelle": "Over threshold",
"Restbahn": "Runway left",
"{0} m ab 30 kt": "{0} m from 30 kt",
"Seitlich überhöht dargestellt. Bahndaten: OurAirports – kleine Abweichungen zur Aerofly-Szenerie sind möglich.": "Lateral scale exaggerated. Runway data: OurAirports – small differences to the Aerofly scenery are possible."
};
const norm = x => x.replace(/\s+/g, ' ').trim();
function t(text, ...args) {
  let r = LANG === 'en' && EN[text] !== undefined ? EN[text] : text;
  args.forEach((v, i) => { r = r.split(`{${i}}`).join(v); });
  return r;
}
// Im Mac-Programmfenster (Photino) gibt es kein window.open – externe Links gehen dort an das Programm,
// das sie im normalen Browser öffnet. Im Browser und unter Windows (WebView2) bleibt alles wie gehabt.
const hostApp = !!(window.external && typeof window.external.sendMessage === 'function');
function openExternal(url) {
  if (hostApp) window.external.sendMessage('open:' + url); else window.open(url, '_blank');
}
document.addEventListener('click', e => {
  if (!hostApp) return;
  const a = e.target.closest ? e.target.closest('a[href]') : null;
  if (!a) return;
  const u = new URL(a.href, location.href);
  if (u.origin !== location.origin) { e.preventDefault(); openExternal(u.href); }
});
const de = (v, d = 0) => Number(v).toLocaleString(LANG === 'en' ? 'en-US' : 'de-DE', { maximumFractionDigits: d, minimumFractionDigits: d });
// Feste Texte der Seite einsammeln (vor dem ersten Füllen), damit sie umgeschaltet werden können.
const staticTexts = [], staticAttrs = [];
(function collectStatic() {
  const w = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  for (let n; (n = w.nextNode());) {
    const k = norm(n.nodeValue);
    if (k && EN[k] !== undefined) staticTexts.push({ node: n, orig: n.nodeValue, key: k });
  }
  document.querySelectorAll('[title],[placeholder]').forEach(el => ['title', 'placeholder'].forEach(at => {
    const v = el.getAttribute(at);
    if (v && EN[norm(v)] !== undefined) staticAttrs.push({ el, at, orig: v, key: norm(v) });
  }));
})();
function applyLang(lang) {
  if (lang !== 'en' && lang !== 'de') return;
  if (lang === LANG) return;
  LANG = lang;
  document.documentElement.lang = lang;
  staticTexts.forEach(x => {
    const lead = x.orig.match(/^\s*/)[0], trail = x.orig.match(/\s*$/)[0];
    x.node.nodeValue = lang === 'en' ? lead + EN[x.key] + trail : x.orig;
  });
  staticAttrs.forEach(x => x.el.setAttribute(x.at, lang === 'en' ? EN[x.key] : x.orig));
  eventCount = -1;
}

const map = L.map('map', { zoomControl: true, attributionControl: true }).setView([51.0, 10.0], 6);
// OpenStreetMap-Kacheln, per CSS-Filter abgedunkelt (kein API-Schlüssel nötig)
L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
  maxZoom: 19, className: 'dark-tiles',
  attribution: '&copy; OpenStreetMap-Mitwirkende'
}).addTo(map);

const routeLine = L.polyline([], { color: '#ff9f1c', weight: 3, opacity: .9, dashArray: '10 6' }).addTo(map);
const trackLine = L.polyline([], { color: '#3fd68a', weight: 3, opacity: .9 }).addTo(map);
let marker = null, routeKey = '', firstFix = true, follow = true;
let trackKnown = 0, trackId = 0, lastFullTrack = 0, lastOpsKey = null;
let lastCalloutId = null, toastTimer = null, eventCount = -1;
let lastWaitKey = false;
let airBase = null; // { sec, at, running }

$('follow').onclick = () => { follow = !follow; $('follow').classList.toggle('on', follow); };
map.on('dragstart', () => { follow = false; $('follow').classList.remove('on'); });

function planeIcon(hdg) {
  return L.divIcon({
    className: '', iconSize: [36, 36], iconAnchor: [18, 18],
    html: `<svg width="36" height="36" viewBox="-18 -18 36 36" style="transform: rotate(${hdg}deg)">
      <path d="M0,-16.8 C1.4,-16.8 2.1,-15.2 2.1,-13 L2.1,-5.2 L15.8,2 L15.8,4.3 L2.1,0.6 L1.7,9.6 L6.6,13.2 L6.6,15.1
        L0.9,13.8 L0,15.8 L-0.9,13.8 L-6.6,15.1 L-6.6,13.2 L-1.7,9.6 L-2.1,0.6 L-15.8,4.3 L-15.8,2 L-2.1,-5.2 L-2.1,-13
        C-2.1,-15.2 -1.4,-16.8 0,-16.8 Z" fill="#ffffff" stroke="#0c0e11" stroke-width="1.1" stroke-linejoin="round"/>
      <rect x="5.3" y="-1.6" width="2.4" height="4.2" rx="1.1" fill="#ffffff" stroke="#0c0e11" stroke-width="0.9"/>
      <rect x="-7.7" y="-1.6" width="2.4" height="4.2" rx="1.1" fill="#ffffff" stroke="#0c0e11" stroke-width="0.9"/></svg>`
  });
}

function fmtAlt(ft) { return ft >= 10000 ? 'FL' + String(Math.round(ft / 100)).padStart(3, '0') : de(Math.round(ft / 10) * 10) + ' ft'; }
function fmtDur(sec) {
  sec = Math.max(0, Math.floor(sec));
  const h = Math.floor(sec / 3600), m = Math.floor(sec % 3600 / 60), s = sec % 60;
  return [h, m, s].map(x => String(x).padStart(2, '0')).join(':');
}
function fmtEta(min) {
  if (min == null) return '–';
  const h = Math.floor(min / 60), m = Math.round(min % 60);
  return h > 0 ? `${h}h ${String(m).padStart(2, '0')}m` : `${m}m`;
}

function showToast(c) {
  $('toastRate').textContent = `${de(c.rate)} fpm`;
  $('toastRating').textContent = c.rating;
  $('toastRating').className = 't3 ' + c.rating;
  $('toast').classList.add('show');
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => $('toast').classList.remove('show'), 12000);
}

function renderEvents(events) {
  const waitKey = !!(lastState && lastState.waitingForStart);
  if (events.length === eventCount && waitKey === lastWaitKey) return;
  eventCount = events.length; lastWaitKey = waitKey;
  const box = $('events');
  const atBottom = box.scrollHeight - box.scrollTop - box.clientHeight < 40;
  box.innerHTML = events.length === 0
    ? '<div class="empty">' + (lastState && lastState.waitingForStart ? t('Bereit – mit „Start“ beginnt die Aufzeichnung.') : t('Noch keine Einträge – Aerofly starten und losrollen.')) + '</div>'
    : events.map(e => `<div class="ev ${e.phaseChange ? 'phase' : 'note'}"><time>${e.time} UTC</time><span></span></div>`).join('');
  // Text sicher einsetzen (kein HTML aus Daten)
  box.querySelectorAll('.ev span').forEach((el, i) => el.textContent = events[i].text);
  if (atBottom) box.scrollTop = box.scrollHeight;
}

// Rückfrage im Flarelog-Fenster statt des Browser-Fensters. Enter bestätigt, Esc bricht ab.
function ask(text, yes, danger = false) {
  return new Promise(resolve => {
    const box = $('askBox'), y = $('askYes'), n = $('askNo');
    $('askText').textContent = text;
    y.textContent = yes || 'OK';
    y.className = 'btn ' + (danger ? 'danger' : 'primary');
    n.textContent = t('Abbrechen');
    const done = v => { box.classList.remove('show'); document.removeEventListener('keydown', key, true); resolve(v); };
    const key = e => {
      if (e.key === 'Escape') { e.preventDefault(); done(false); }
      else if (e.key === 'Enter') { e.preventDefault(); done(true); }
    };
    y.onclick = () => done(true);
    n.onclick = () => done(false);
    box.onclick = e => { if (e.target === box) done(false); };
    document.addEventListener('keydown', key, true);
    box.classList.add('show');
    (danger ? n : y).focus();
  });
}
let snackTimer = null, lastState = null, quitting = false;
let setupShown = false, setupAuto = false, setupDismissed = false;
function snack(text, ok = true) {
  const el = $('snack');
  el.textContent = text; el.className = 'snack show' + (ok ? '' : ' bad');
  clearTimeout(snackTimer); snackTimer = setTimeout(() => el.className = 'snack', 4500);
}
async function post(path, body) {
  try {
    const r = await fetch(path, { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Acars': '1' },
      body: JSON.stringify(body ?? {}) });
    const res = await r.json();
    snack(res.message, res.ok);
    tick();
    return res;
  } catch (e) { snack(t('Keine Verbindung zu Flarelog'), false); return { ok: false }; }
}

function openSettings() {
  const st = lastState && lastState.settings;
  if (st) {
    $('setSb').value = st.simBriefUser ?? '';
    $('setSbAuto').checked = st.loadSimBriefOnStart;
    $('setVoice').checked = st.voice;
    $('setCabin').checked = st.cabin;
    fillCueModes(st);
    loadPacks();
    $('setManualStart').checked = st.manualStart;
    $('setCabinVol').value = st.cabinVolume ?? 100;
    $('setCabinVolVal').textContent = ($('setCabinVol').value) + ' %';
    $('setAutoFinish').checked = st.autoFinish;
    $('setSoundFolder').textContent = st.soundFolder;
    $('setFolder').textContent = '';
    $('setFolderPath').value = st.reportFolder;
    $('quitField').style.display = st.canQuit && !hostApp ? 'block' : 'none';
    $('setVersion').textContent = t('Flarelog {0} · ACARS für Aerofly FS 4 – Daten: OurAirports (gemeinfrei), OpenStreetMap-Mitwirkende, SimBrief.', st.version);
    $('setLang').value = st.language || 'auto';
    $('setUdp').textContent = t('Empfang auf UDP-Port {0}. In Aerofly: Sonstige Einstellungen → „Sende Fluginformation an IP Addresse“ an, Broadcast IP 127.0.0.1, Port {0}.', st.udpPort);
  }
  $('overlay').classList.add('show');
}
$('navSettings').onclick = openSettings;

// „Was ist neu?“: Änderungsliste (Markdown) als Liste anzeigen; nach einem Update einmal von selbst.
function mdToHtml(md) {
  const esc = s => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
  const inline = s => esc(s).replace(/\*\*(.+?)\*\*/g, '<b>$1</b>').replace(/`(.+?)`/g, '<code>$1</code>');
  let html = '', items = [], cur = null, note = null;
  const flush = () => {
    if (items.length) html += '<ul>' + items.map(i => '<li>' + inline(i) + '</li>').join('') + '</ul>';
    if (note !== null) html += '<div class="newsnote">' + inline(note.trim()) + '</div>';
    items = []; cur = null; note = null;
  };
  for (const line of md.split(/\r?\n/)) {
    if (line.startsWith('# ')) continue;
    // Hervorgehobener Hinweis (Zeilen mit „> “) – z. B. eine Änderung, die jeder kennen sollte
    if (line.startsWith('>')) { if (note === null) { flush(); note = ''; } note += ' ' + line.replace(/^>\s?/, ''); continue; }
    if (note !== null) flush();
    if (line.startsWith('## ')) { flush(); html += '<h4>' + inline(line.slice(3)) + '</h4>'; }
    else if (line.startsWith('- ')) { items.push(line.slice(2)); cur = items.length - 1; }
    else if (line.trim() && cur !== null) items[cur] += ' ' + line.trim();
    else if (!line.trim()) { /* Leerzeile */ }
  }
  flush();
  return html;
}
async function openNews() {
  try {
    const r = await fetch('/api/changelog', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Acars': '1' }, body: '{}' });
    const res = await r.json();
    if (!res.ok) { snack(res.message, false); return; }
    $('newsBody').innerHTML = mdToHtml(res.text);
  } catch (e) { return; }
  $('overlay').classList.remove('show');
  $('newsOverlay').classList.add('show');
}
function closeNews() {
  $('newsOverlay').classList.remove('show');
  fetch('/api/news-seen', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Acars': '1' }, body: '{}' }).catch(() => {});
}
let newsChecked = false, updateToastFor = null;
$('btnNews').onclick = openNews;
$('btnNewsClose').onclick = closeNews;
$('newsOverlay').onclick = e => { if (e.target.id === 'newsOverlay') closeNews(); };
$('btnClose').onclick = () => $('overlay').classList.remove('show');
$('overlay').onclick = e => { if (e.target.id === 'overlay') $('overlay').classList.remove('show'); };
$('btnFolder').onclick = () => post('/api/open-reports');
$('btnSetupHide').onclick = () => { setupDismissed = true; $('setupCard').classList.remove('show'); };
$('btnSetup').onclick = () => { $('overlay').classList.remove('show'); setupDismissed = false; setupAuto = false; $('setupCard').classList.add('show'); };
$('btnSupport').onclick = () => post('/api/support-zip');
async function setFolder(path) {
  const res = await post('/api/report-folder', { path, move: $('setFolderMove').checked });
  if (res.ok && lastState) { await tick(); $('setFolderPath').value = lastState.settings.reportFolder; }
}
$('btnFolderApply').onclick = () => setFolder($('setFolderPath').value);
$('btnFolderDefault').onclick = () => setFolder('');
$('setFolderPath').onkeydown = e => { if (e.key === 'Enter') setFolder($('setFolderPath').value); };
$('btnVoiceTest').onclick = () => post('/api/voice-test');
$('btnCabinTest').onclick = () => post('/api/cabin-test');
$('btnSbClear').onclick = async () => { if (await ask(t('Geladenen SimBrief-Plan verwerfen?'), t('Verwerfen'))) { resetMap(); post('/api/simbrief-clear'); } };
$('btnSoundFolder').onclick = () => post('/api/open-sounds');
$('btnSoundRestore').onclick = async () => { if (await ask(t('Alle Ansagen auf die mitgelieferten zurücksetzen? Eigene Dateien gleichen Namens werden ersetzt.'), t('Zurücksetzen'), true)) { await post('/api/sounds-restore'); loadPacks(); } };
$('btnQuit').onclick = async () => {
  if (!(await ask(t('Flarelog beenden?'), t('Beenden'), true))) return;
  const res = await post('/api/quit');
  if (res.ok) {
    quitting = true;
    document.body.innerHTML = '<div style="display:flex;height:100vh;align-items:center;justify-content:center;' +
      'color:#8b93a0;font:15px system-ui,sans-serif">' + t('Flarelog wurde beendet. Dieses Fenster kann geschlossen werden.') + '</div>';
  }
};
$('setLang').onchange = async () => { const res = await post('/api/settings', { language: $('setLang').value }); if (res.ok && lastState) tick(); };
$('setVoice').onchange = () => post('/api/settings', { voice: $('setVoice').checked });
$('setCabin').onchange = () => post('/api/settings', { cabinAnnouncements: $('setCabin').checked });
$('setManualStart').onchange = () => post('/api/settings', { manualStart: $('setManualStart').checked });
$('setAutoFinish').onchange = () => post('/api/settings', { autoFinish: $('setAutoFinish').checked });
$('btnStart').onclick = () => post('/api/start');
// Kabinenbesatzungen: Standard plus Zusatz-Packs von AeRodri; nicht installierte werden bei Auswahl geladen.
let packList = [];
async function loadPacks() {
  const res = await api('/api/soundpacks');
  if (!res.ok) return;
  packList = res.data.packs;
  const sel = $('setPack');
  sel.innerHTML = '';
  const std = document.createElement('option'); std.value = ''; std.textContent = t('Standard (AeRodri 1.1)'); sel.appendChild(std);
  packList.forEach(p => {
    const o = document.createElement('option'); o.value = p.id;
    o.textContent = p.name + (p.installed ? '' : ` – ${t('herunterladen')}${p.sizeBytes ? ' (' + Math.round(p.sizeBytes / 1048576) + ' MB)' : ''}`);
    sel.appendChild(o);
  });
  sel.value = res.data.active || '';
  $('packInfo').textContent = packList.length ? '' : t('Zusätzliche Besatzungen erscheinen hier, sobald eine Internetverbindung besteht.');
}
$('setPack').onchange = async () => {
  const id = $('setPack').value;
  const p = packList.find(x => x.id === id);
  $('setPack').disabled = true;
  if (p && !p.installed) { $('packInfo').textContent = t('„{0}“ wird heruntergeladen …', p.name); snack(t('„{0}“ wird heruntergeladen …', p.name)); }
  const res = await post('/api/soundpack', { id });
  $('setPack').disabled = false;
  await loadPacks();
};
$('setCabinVol').oninput = () => { $('setCabinVolVal').textContent = $('setCabinVol').value + ' %'; };
$('setCabinVol').onchange = () => post('/api/settings', { cabinVolume: Number($('setCabinVol').value) });
$('setSbAuto').onchange = () => post('/api/settings', { loadSimBriefOnStart: $('setSbAuto').checked });
$('setSb').onchange = () => post('/api/settings', { simBriefUser: $('setSb').value });
$('btnSbLoad').onclick = async () => {
  $('btnSbLoad').disabled = true;
  await post('/api/settings', { simBriefUser: $('setSb').value });
  const res = await post('/api/simbrief', { user: $('setSb').value });
  $('btnSbLoad').disabled = false;
  if (res.ok) { $('overlay').classList.remove('show'); }
};
$('btnFinish').onclick = async () => { if (await ask(t('Aufzeichnung beenden und Bericht jetzt speichern?'), t('Beenden'))) post('/api/finish'); };
$('btnNew').onclick = () => { resetMap(); post('/api/newflight'); };

async function fetchWeather(icao) {
  $('btnWxFetch').disabled = true;
  let res;
  try {
    const r = await fetch('/api/weather', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Acars': '1' },
      body: JSON.stringify({ icao }) });
    res = await r.json();
  } catch (e) { res = { ok: false, message: t('Keine Verbindung zu Flarelog') }; }
  $('btnWxFetch').disabled = false;
  if (!res.ok) { snack(res.message, false); return; }
  const d = res.data;
  $('wxStation').value = d.icao;
  $('wxName').textContent = d.name ? `· ${d.name}` : '';
  $('wxMetar').textContent = d.metar || t('kein METAR verfügbar');
  $('wxSummary').textContent = d.summary ? t('Für Aerofly: {0}', d.summary) : '';
  $('wxTaf').textContent = d.taf || t('kein TAF verfügbar (nicht jeder Platz hat einen)');
  $('wxFetched').textContent = t('Abgerufen um {0} Uhr', d.fetched);
  $('wxResult').style.display = 'block';
}
function openWeather() {
  const st = lastState && lastState.settings;
  const chips = $('wxChips'); chips.innerHTML = '';
  (st && st.weatherStations || []).forEach((icao, i, all) => {
    const b = document.createElement('button');
    b.className = 'btn'; b.textContent = (all.length > 1 ? (i === 0 ? 'DEP ' : 'ARR ') : '') + icao;
    b.onclick = () => fetchWeather(icao);
    chips.appendChild(b);
  });
  $('weatherOverlay').classList.add('show');
  fetchWeather($('wxStation').value.trim() || null);
}
$('navWeather').onclick = openWeather;
$('btnWxClose').onclick = () => $('weatherOverlay').classList.remove('show');
$('weatherOverlay').onclick = e => { if (e.target.id === 'weatherOverlay') $('weatherOverlay').classList.remove('show'); };
$('btnWxFetch').onclick = () => fetchWeather($('wxStation').value.trim());
$('wxStation').onkeydown = e => { if (e.key === 'Enter') fetchWeather($('wxStation').value.trim()); };
function segSet(id, on) { [...$(id).children].forEach(b => b.classList.toggle('on', (b.dataset.v === '1') === !!on)); }
$('alLive').onchange = () => post('/api/airline/live', { on: $('alLive').checked });
$('segTime').onclick = e => { if (e.target.dataset.v) post('/api/conditions', { realTime: e.target.dataset.v === '1' }); };
$('segWx').onclick = e => { if (e.target.dataset.v) post('/api/conditions', { realWeather: e.target.dataset.v === '1' }); };
$('wxIcao').onchange = () => post('/api/conditions', { weatherIcao: $('wxIcao').value });
$('btnCopy').onclick = async () => {
  let res;
  try {
    const r = await fetch('/api/pirep-text', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Acars': '1' }, body: '{}' });
    res = await r.json();
  } catch (e) { snack(t('Keine Verbindung zu Flarelog'), false); return; }
  if (!res.ok) { snack(res.message, false); return; }
  let copied = false;
  try { await navigator.clipboard.writeText(res.text); copied = true; } catch (e) { /* Ersatzweg unten */ }
  if (!copied) {
    const ta = document.createElement('textarea');
    ta.value = res.text; document.body.appendChild(ta); ta.select();
    try { copied = document.execCommand('copy'); } catch (e) { copied = false; }
    ta.remove();
  }
  snack(copied ? res.message : t('Kopieren nicht möglich'), copied);
};

// inputs = true nur beim Öffnen: sonst würde die laufende Aktualisierung Eingaben überschreiben.
function fillAirline(inputs) {
  const a = lastState && lastState.airline;
  if (!a) return;
  if (inputs) { $('alUrl').value = a.url || ''; $('alKey').value = ''; $('alLive').checked = !!a.liveTracking; }
  $('alLiveInfo').textContent = a.liveInfo || '';
  $('alTitle').textContent = a.presetName || 'Airline';
  $('alKeyHint').textContent = a.hasKey
    ? t('Ein Schlüssel ist gespeichert. Nur ausfüllen, um ihn zu ersetzen.')
    : t('Wird verschlüsselt auf diesem Computer gespeichert und nur an die Airline gesendet.');
  $('alPilot').innerHTML = '';
  if (a.pilot) {
    const sp = document.createElement('span'); sp.className = 'ok-text';
    sp.textContent = '✓ ' + t('Angemeldet als {0}', a.pilot) + (a.pilotAirport ? ' · ' + t('aktuell in {0}', a.pilotAirport) : '');
    $('alPilot').appendChild(sp);
  }
  $('alUpdated').textContent = a.updated ? t('Stand {0} UTC', a.updated) : '';
  const box = $('alBookings');
  box.innerHTML = '';
  if (a.pilot && a.bookings.length === 0) {
    box.innerHTML = '<div class="hint">' + t('Keine gebuchten Flüge. Auf der Webseite einen Flug buchen und „Aktualisieren“ klicken.') + '</div>';
  }
  a.bookings.forEach(b => {
    const el = document.createElement('div');
    el.className = 'booking' + (b.flightId === a.selected ? ' sel' : '');
    const l1 = document.createElement('div'); l1.className = 'l1';
    const n = document.createElement('span'); n.textContent = b.ident;
    if (b.suffix) { const sx = document.createElement('span'); sx.className = 'suffix'; sx.textContent = b.suffix; n.appendChild(sx); }
    const r = document.createElement('span'); r.textContent = `${b.dep} → ${b.arr}`;
    l1.append(n, r);
    const l2 = document.createElement('div'); l2.className = 'l2';
    const parts = [];
    if (b.aircraft) parts.push(b.aircraft);
    if (b.timeMin) parts.push(fmtEta(b.timeMin));
    if (b.distanceNm) parts.push(`${de(b.distanceNm)} nm`);
    if (b.route) parts.push(b.route);
    l2.textContent = parts.join(' · ');
    el.append(l1, l2);
    el.onclick = () => post('/api/airline/select', { flightId: b.flightId === a.selected ? null : b.flightId });
    box.appendChild(el);
  });
}
$('navAirline').onclick = () => { fillAirline(true); $('airlineOverlay').classList.add('show'); };
$('alUrl').onchange = () => post('/api/settings', { airlineUrl: $('alUrl').value });
$('btnAirlineClose').onclick = () => $('airlineOverlay').classList.remove('show');
$('airlineOverlay').onclick = e => { if (e.target.id === 'airlineOverlay') $('airlineOverlay').classList.remove('show'); };
$('btnAlConnect').onclick = async () => {
  $('btnAlConnect').disabled = true;
  await post('/api/airline/connect', { url: $('alUrl').value, apiKey: $('alKey').value });
  $('alKey').value = '';
  $('btnAlConnect').disabled = false;
};
$('btnAlRefresh').onclick = () => post('/api/airline/refresh');

function fmtMin(m) { return m == null ? '–' : fmtDur(m * 60).slice(0, 5); }
function fillSubmit(full) {
  const su = lastState && lastState.submit, a = lastState && lastState.airline;
  if (!su) return;
  $('suFlight').textContent = su.free ? t('Freier Flug') : (su.flight ?? '–');
  $('suFreeField').style.display = su.free ? 'block' : 'none';
  if (full && su.free && !$('suFlightNo').value && su.flightNumberHint) $('suFlightNo').value = su.flightNumberHint;
  $('suRoute').textContent = su.dep ? `${su.dep} → ${su.arr}` : '–';
  $('suBlock').textContent = fmtMin(su.blockMin);
  $('suAir').textContent = fmtMin(su.airMin);
  $('suRate').textContent = su.landingRate != null ? `${de(su.landingRate)} fpm` : '–';
  $('suLanded').textContent = su.landedAt ?? '–';
  const warn = [];
  if (su.problem) warn.push(su.problem);
  if (su.landedAt && su.arr && su.landedAt !== su.arr) warn.push(t('Gelandet in {0}, gebucht war {1}.', su.landedAt, su.arr));
  const ck = su.aircraftCheck;
  if (ck && ck.ok === false) warn.push(t('Flugzeug prüfen: ') + ck.text);
  $('suCheck').textContent = ck && ck.ok !== false ? (ck.ok ? '✓ ' : '') + ck.text : '';
  $('suCheck').className = 'hint' + (ck && ck.ok ? ' ok-text' : '');
  $('suWarn').style.display = warn.length ? 'block' : 'none';
  $('suWarn').textContent = warn.join(' ');
  $('btnSubmitSend').disabled = !su.available || su.sending;
  $('btnSubmitSend').textContent = su.sending ? t('Wird gesendet …') : t('Jetzt einreichen');
  if (full && a) {
    const sel = $('suAircraft'), keep = sel.value;
    const hint = (su.aircraftHint || '').toUpperCase();
    const score = f => {
      let p = 0;
      if (su.dep && f.airport === su.dep) p += 2;
      if (hint && [f.icao, f.type].some(v => (v || '').toUpperCase() === hint)) p += 1;
      return p;
    };
    const list = [...a.fleet].sort((x, y) => score(y) - score(x) || String(x.reg).localeCompare(String(y.reg)));
    sel.innerHTML = '';
    $('suFleetInfo').textContent = a.fleetInfo ? t('Antwort der Airline: {0}', a.fleetInfo) : '';
    if (su.bookedAircraftId) {
      const o = document.createElement('option');
      o.value = su.bookedAircraftId;
      o.textContent = su.bookedAircraft + ' ' + t('(aus der Buchung)');
      sel.appendChild(o);
    }
    if (list.length === 0 && !su.bookedAircraftId) { const o = document.createElement('option'); o.value = ''; o.textContent = t('Keine Flugzeuge in der Liste – Kennzeichen eingeben'); sel.appendChild(o); }
    list.filter(f => f.id !== su.bookedAircraftId).forEach(f => {
      const o = document.createElement('option');
      o.value = f.id;
      o.textContent = `${f.reg} · ${f.type ?? f.icao ?? ''}` + (f.airport ? ` · in ${f.airport}` : '');
      sel.appendChild(o);
    });
    if (keep && [...sel.options].some(o => o.value === keep)) sel.value = keep;
  }
}
async function openSubmit() {
  fillSubmit(false);
  $('submitOverlay').classList.add('show');
  await post('/api/airline/fleet');
  fillSubmit(true);
}
$('btnSubmit').onclick = openSubmit;
$('btnSubmitClose').onclick = () => $('submitOverlay').classList.remove('show');
$('submitOverlay').onclick = e => { if (e.target.id === 'submitOverlay') $('submitOverlay').classList.remove('show'); };
$('btnSubmitted').onclick = () => { if (lastState && lastState.submit.url) openExternal(lastState.submit.url); };
$('btnSubmitSend').onclick = async () => {
  const reg = $('suReg').value.trim();
  const id = reg ? '' : $('suAircraft').value;
  if (!id && !reg) { snack(t('Bitte ein Flugzeug auswählen oder ein Kennzeichen eingeben.'), false); return; }
  if (!(await ask(t('PIREP jetzt an die Airline senden?'), t('Senden')))) return;
  $('btnSubmitSend').disabled = true;
  const res = await post('/api/airline/submit', { aircraftId: id, registration: reg, notes: $('suNotes').value,
    flightNumber: $('suFlightNo').value });
  if (res.ok) $('submitOverlay').classList.remove('show');
  fillSubmit(false);
};

const routeMarkers = [];
function clearRoute() { routeLine.setLatLngs([]); routeMarkers.forEach(m => m.remove()); routeMarkers.length = 0; }
function resetMap() {
  clearRoute(); routeKey = ''; trackLine.setLatLngs([]); eventCount = -1; trackKnown = 0;
  $('landing').style.display = 'none'; airBase = null;
}

let ticking = false, tickAgain = false;
async function tick() {
  // Nie zwei Abfragen gleichzeitig: Sonst würden neue Spurpunkte doppelt angehängt.
  // Kommt währenddessen ein Aufruf (z. B. nach einem Klick), läuft direkt danach noch eine Abfrage.
  if (quitting) return;
  if (ticking) { tickAgain = true; return; }
  ticking = true;
  try {
    do { tickAgain = false; await tickInner(); } while (tickAgain && !quitting);
  } finally { ticking = false; }
}
async function tickInner() {
  let s;
  try {
    // Spur: nur neue Punkte holen; die ganze (geglättete) Spur regelmäßig neu – am Boden öfter, wegen der Glättung.
    const fullEvery = lastState && lastState.sample && lastState.sample.gsKt < 50 ? 5000 : 30000;
    const wantFull = trackKnown === 0 || performance.now() - lastFullTrack > fullEvery;
    const r = await fetch(wantFull ? '/api/state' : `/api/state?known=${trackKnown}&tid=${trackId}`, { cache: 'no-store' });
    s = await r.json();
    lastState = s;
    updatePa(s.settings);
    updateGlide(s.glide);
    if (s.settings && s.settings.lang) applyLang(s.settings.lang);
    if (!newsChecked && s.settings) { newsChecked = true; if (s.settings.showNews) openNews(); }
  } catch (e) {
    $('conn').className = 'conn'; $('conn').lastChild.textContent = t('Keine Verbindung zu Flarelog');
    return;
  }

  // Verbindung
  const conn = $('conn');
  if (s.paused) { conn.className = 'conn pause'; conn.lastChild.textContent = t('Simulator pausiert'); }
  else if (s.connected) { conn.className = 'conn ok'; conn.lastChild.textContent = t('Verbunden mit {0}', s.source ?? 'Aerofly'); }
  else { conn.className = 'conn'; conn.lastChild.textContent = t('Keine Daten – Aerofly mit „Sende Fluginformation an IP“?'); }
  $('banner').style.display = s.paused ? 'block' : 'none';
  $('notice').textContent = s.pendingPlan ? t('Nächster Flug: {0}', s.pendingPlan) : (s.notices.length ? s.notices[s.notices.length - 1] : '');
  $('btnFinish').style.display = s.inProgress ? 'inline-block' : 'none';
  $('btnStart').style.display = s.waitingForStart ? 'inline-block' : 'none';
  // Update: kein Balken, sondern ein roter Punkt am Zahnrad, Details in den Einstellungen, einmal kurz ein Hinweis.
  $('updDot').style.display = s.update ? 'block' : 'none';
  $('updField').style.display = s.update ? 'block' : 'none';
  if (s.update) {
    $('updText').textContent = t('Version {0} ist verfügbar.', s.update.version);
    $('btnUpdate').onclick = () => openExternal(s.update.url);
    if (updateToastFor !== s.update.version) { updateToastFor = s.update.version; snack(t('Version {0} ist verfügbar – Details unter Einstellungen.', s.update.version)); }
  }
  $('btnNew').style.display = (s.reportSaved || s.finished) ? 'inline-block' : 'none';
  $('btnCopy').style.display = s.landing ? 'inline-block' : 'none';
  const canSubmit = s.airline.hasKey && !!s.airline.pilot && !s.submit.pirepId && (s.reportSaved || s.finished);
  $('btnSubmit').style.display = canSubmit ? 'inline-block' : 'none';
  $('btnSubmitted').style.display = s.submit.pirepId ? 'inline-block' : 'none';
  if ($('submitOverlay').classList.contains('show')) fillSubmit(false);
  if (!s.landing) { $('landing').style.display = 'none'; lastOpsKey = null; }

  // Einrichtungs-Check: solange noch nie Daten kamen, sonst nur auf Wunsch
  if (s.setup) {
    $('setupPort').textContent = s.settings ? s.settings.udpPort : '49002';
    $('setupAerofly').classList.toggle('ok', !!s.setup.aeroflyRunning || s.connected);
    $('setupData').classList.toggle('ok', !!s.connected);
    if (s.connected && setupAuto) { $('setupCard').classList.remove('show'); setupAuto = false; }
    if (!s.setup.everReceived && !setupDismissed && !setupShown) {
      setupShown = true; setupAuto = true;
      setTimeout(() => { if (lastState && !lastState.setup.everReceived && !setupDismissed) $('setupCard').classList.add('show'); }, 8000);
    }
  }

  // Kopfzeile
  const h = s.header;
  const tracking = s.connected && !s.finished;
  $('trk').className = 'tracking' + (tracking ? ' on' : '');
  $('trk').lastChild.textContent = s.finished ? t('Beendet') : tracking ? 'Tracking' : t('Bereit');
  $('fn').textContent = h.flight ?? t('Freier Flug');
  $('rt').textContent = `${h.origin ?? '····'} — ${h.destination ?? '····'}`;
  $('sb').style.display = h.simbrief ? 'inline-block' : 'none';
  $('simAc').style.display = h.simAircraft ? 'inline' : 'none';
  $('simAc').textContent = h.simAircraft || '';
  $('simAc').title = h.simAircraftCode ? t('In Aerofly gewählt: {0}', h.simAircraftCode) : '';
  if (s.settings) {
    segSet('segTime', s.settings.realTime);
    segSet('segWx', s.settings.realWeather);
    $('condStatus').textContent = s.settings.conditionsStatus || '';
    $('wxIcaoRow').style.display = s.settings.realWeather ? 'flex' : 'none';
    if (document.activeElement !== $('wxIcao')) $('wxIcao').value = s.settings.weatherIcao || '';
    $('wxAuto').style.display = s.settings.realWeather ? 'block' : 'none';
    $('wxAuto').textContent = s.settings.weatherAuto
      ? t('Wetter von {0}. SimBrief-Plan und Buchung haben Vorrang vor der Eingabe.', s.settings.weatherAuto)
      : t('Kein Abflugplatz bekannt – bitte ICAO eintragen.');
  }
  const ri = s.settings && s.settings.routeInfo;
  $('routeCard').style.display = ri ? 'block' : 'none';
  if (ri) {
    $('rcDep').textContent = [ri.dep, ri.depRwy].filter(Boolean).join(' ');
    $('rcSid').textContent = ri.sid ? `SID ${ri.sid}` : '';
    const w = ri.waypoints || [];
    $('rcWpts').textContent = w.length ? w.join(' · ') : t('direkt');
    $('rcWpts').title = w.join(' ');
    $('rcArr').textContent = [ri.arr, ri.arrRwy].filter(Boolean).join(' ');
    $('rcStar').textContent = ri.star ? `STAR ${ri.star}` : '';
    $('rcSrc').textContent = t('Plan aus SimBrief');
  }
  $('bookingTag').style.display = h.booking ? 'inline-block' : 'none';
  if (h.booking) $('bookingTag').textContent = t('Buchung {0}', h.booking);
  $('liveTag').style.display = s.airline && s.airline.live ? 'inline-block' : 'none';
  if (s.airline) $('liveTag').title = s.airline.liveInfo || t('Live an die Airline');
  if ($('airlineOverlay').classList.contains('show')) fillAirline(false);
  $('ac').textContent = h.aircraft ?? '';
  $('tod').textContent = s.progress && s.progress.todNm != null ? `TOD in ${de(s.progress.todNm)} nm` : '';

  // Werte
  const p = s.sample;
  if (p) {
    $('alt').textContent = fmtAlt(p.altFt);
    $('gs').textContent = `${de(p.gsKt)} kts`;
    const vs = Math.round(p.vsFpm / 10) * 10;
    $('vs').innerHTML = '';
    const arrow = document.createElement('span');
    arrow.className = vs > 100 ? 'up' : vs < -100 ? 'down' : '';
    arrow.textContent = (vs > 100 ? '▲ ' : vs < -100 ? '▼ ' : '') + `${de(vs)} fpm`;
    $('vs').appendChild(arrow);
    const hd = p.hdgMag ?? p.hdg;
    $('hdg').textContent = `${String(Math.round(hd) % 360).padStart(3, '0')}°`;
    $('hdgLabel').textContent = p.hdgIsMag === false ? t('Kurs (rw)') : t('Kurs (mw)');
  }
  $('dtg').textContent = s.progress ? `${de(s.progress.dtgNm)} nm` : '–';
  airBase = s.airTimeSec == null ? null
    : { sec: s.airTimeSec, at: performance.now(), running: s.connected && !s.paused && !s.landing };
  $('phase').textContent = s.paused ? t('Pause') : s.phase;
  if (s.progress) {
    $('next').innerHTML = '';
    $('next').append(s.progress.next + ' ');
    const sm = document.createElement('small'); sm.textContent = `${de(s.progress.nextNm)} nm`;
    $('next').appendChild(sm);
  } else { $('next').textContent = '–'; }
  $('eta').textContent = fmtEta(s.progress ? s.progress.etaMin : null);

  // Landung
  if (s.landing) {
    $('landing').style.display = 'block';
    $('ldgRate').textContent = `${de(s.landing.rate)} fpm`;
    $('ldgRating').textContent = s.landing.rating;
    $('ldgRating').className = 'big ' + s.landing.rating;
    $('ldgApt').textContent = s.landing.airport ?? '';
    $('ldgGs').textContent = s.landing.gsKt != null ? t('bei {0} kt Groundspeed', de(s.landing.gsKt)) : '';
    const an = s.landing.analysis, more = [];
    if (an) {
      more.push(`Bounces ${an.bounces}`);
      if (an.approachVsSigmaFpm != null)
        more.push(t('Endanflug') + ` ${an.approachRating} · σ ${de(an.approachVsSigmaFpm)} fpm · Ø ${de(an.approachVsMeanFpm)} fpm`);
      if (an.rolloutM != null) more.push(`Rollout ${de(an.rolloutM)} m`);
      if (an.arrivalRunway) more.push(t('Bahn {0}', an.arrivalRunway) + (an.departureRunway ? ' ' + t('(Start {0})', an.departureRunway) : ''));
      if (an.maxSimRate > 1) more.push('⚠ ' + t('Zeitraffer bis {0}×', de(an.maxSimRate, 1)));
      if (an.slewEvents > 0) more.push(`⚠ Slew ${an.slewEvents}×`);
    }
    $('ldgMore').textContent = more.join('\n');
    $('ldgMore').style.whiteSpace = 'pre-line';
    // Nur neu zeichnen, wenn sich etwas geändert hat (die Auswertung kommt jede Sekunde).
    const opsKey = an ? JSON.stringify([LANG, an.opsGrade, an.opsEvents, an.runwayLanding]) : '';
    if (opsKey !== lastOpsKey) {
      lastOpsKey = opsKey;
      fillOps($('ldgOps'), an ? an.opsGrade : null, an ? an.opsEvents : null, false);
      fillRunway($('ldgRwy'), an ? an.runwayLanding : null, false);
    }
  }
  if (s.lastCallout && s.lastCallout.id !== lastCalloutId) {
    if (lastCalloutId !== null || Date.now() - s.lastCallout.id < 30000) showToast(s.lastCallout);
    lastCalloutId = s.lastCallout.id;
  }

  // Karte
  // Route neu zeichnen, sobald sich der Plan ändert (neuer Plan geladen oder verworfen).
  const key = s.route ? s.route.map(w => w.ident).join(',') : '';
  if (key !== routeKey) {
    clearRoute();
    routeKey = key;
  }
  if (key && routeMarkers.length === 0 && s.route.length > 1) {
    routeLine.setLatLngs(s.route.map(w => [w.lat, w.lon]));
    s.route.forEach((w, i) => {
      const apt = i === 0 || i === s.route.length - 1;
      // Flughäfen rot, Wegpunkte orange – heben sich von der dunklen Karte und der grünen Spur ab.
      const m = L.circleMarker([w.lat, w.lon], { radius: apt ? 7 : 4,
        color: '#111', fillColor: apt ? '#f05a5a' : '#ff9f1c', fillOpacity: 1, weight: 1.5 }).addTo(map);
      routeMarkers.push(m);
      // Flughäfen: Name dauerhaft unter dem Punkt. Wegpunkte: Kärtchen ÜBER dem Punkt, damit der Mauszeiger,
      // der von unten kommt, es nicht verdeckt.
      m.bindTooltip(w.ident, apt
        ? { permanent: true, direction: 'bottom', className: 'wpt-label apt' }
        : { direction: 'top', offset: [0, -10], className: 'wpt-label' });
    });
    if (!p) map.fitBounds(routeLine.getBounds(), { padding: [50, 50] });
  }
  // Abschnitte: an Sprüngen (Time skip) keine Verbindungslinie. Meist kommen nur die neuen Punkte.
  if (s.track) {
    trackLine.setLatLngs(s.track);
    lastFullTrack = performance.now();
  } else if (s.trackAdd && s.trackAdd.length) {
    const segs = trackLine.getLatLngs();
    if (segs.length && Array.isArray(segs[segs.length - 1])) {
      const lastSeg = segs[segs.length - 1];
      s.trackAdd.forEach(pt => lastSeg.push(L.latLng(pt[0], pt[1])));
      trackLine.setLatLngs(segs);
    } else trackLine.setLatLngs([s.trackAdd]);
  }
  trackKnown = s.trackCount || 0;
  trackId = s.trackId || 0;
  if (p) {
    const pos = [p.lat, p.lon];
    // Symbol nur einmal anlegen und danach nur drehen – nicht jede Sekunde neu bauen.
    if (!marker) marker = L.marker(pos, { icon: planeIcon(0), zIndexOffset: 1000 }).addTo(map);
    else marker.setLatLng(pos);
    const svg = marker.getElement() && marker.getElement().querySelector('svg');
    if (svg) svg.style.transform = `rotate(${p.hdg}deg)`;
    if (firstFix) { map.setView(pos, 12); firstFix = false; }
    else if (follow) {
      // Nur nachführen, wenn das Flugzeug merklich aus der Mitte gewandert ist; kurz statt dauernd animieren.
      const c = map.latLngToContainerPoint(pos), size = map.getSize();
      if (Math.abs(c.x - size.x / 2) > 3 || Math.abs(c.y - size.y / 2) > 3) map.panTo(pos, { animate: true, duration: .5, noMoveStart: true });
    }
  }

  renderEvents(s.events);
}

// Air Time läuft zwischen den Abfragen flüssig weiter
setInterval(() => {
  if (!airBase) { $('air').textContent = '–'; return; }
  const extra = airBase.running ? (performance.now() - airBase.at) / 1000 : 0;
  $('air').textContent = fmtDur(airBase.sec + extra);
}, 250);

// ---------- Kabinenansagen auf Knopfdruck ----------
const CUE_NAMES = {
  'Welcome_Onboard.wav': 'Begrüßung', 'Pushback_Start.wav': 'Pushback', 'Safety_Briefing.wav': 'Sicherheitseinweisung',
  'Climbing_Message.wav': 'Steigflug-Ansage', 'Cruise_Altitude.wav': 'Reiseflughöhe', 'Descending_Start.wav': 'Sinkflug-Ansage',
  'After_Touchdown.wav': 'Nach der Landung',
};
const cueName = c => t(CUE_NAMES[c] || c.replace(/\.wav$/i, '').replace(/_/g, ' '));
let paKey = null;
function updatePa(st) {
  const cues = st && st.cabin && Array.isArray(st.cabinCues) ? st.cabinCues.filter(c => c.mode !== 'off') : [];
  $('paBtn').style.display = cues.length ? 'block' : 'none';
  if (!cues.length) { $('paMenu').classList.remove('show'); $('paBtn').classList.remove('open'); }
  const key = LANG + JSON.stringify(cues);
  if (key === paKey) return;
  paKey = key;
  const m = $('paMenu'); m.innerHTML = '';
  const title = document.createElement('div'); title.className = 'patitle'; title.textContent = t('Kabinenansagen'); m.appendChild(title);
  cues.forEach(c => {
    const b = document.createElement('button');
    const n = document.createElement('span'); n.textContent = cueName(c.cue); b.appendChild(n);
    if (c.mode === 'auto') { const sm = document.createElement('small'); sm.textContent = t('auto'); b.appendChild(sm); }
    b.onclick = () => post('/api/cabin-play', { cue: c.cue });
    m.appendChild(b);
  });
  const stop = document.createElement('button'); stop.className = 'stop'; stop.textContent = t('Ansage stoppen');
  stop.onclick = () => post('/api/cabin-stop');
  m.appendChild(stop);
}
$('paBtn').onclick = () => { const open = $('paMenu').classList.toggle('show'); $('paBtn').classList.toggle('open', open); };
map.on('click', () => { $('paMenu').classList.remove('show'); $('paBtn').classList.remove('open'); });
function fillCueModes(st) {
  const g = $('cueModes'); g.innerHTML = '';
  (st.cabinCues || []).forEach(c => {
    const n = document.createElement('span'); n.textContent = cueName(c.cue);
    const sel = document.createElement('select');
    [['manual', t('Auf Knopfdruck')], ['auto', t('Automatisch')], ['off', t('Aus')]].forEach(([v, txt]) => {
      const o = document.createElement('option'); o.value = v; o.textContent = txt; if (c.mode === v) o.selected = true; sel.appendChild(o);
    });
    sel.onchange = () => post('/api/settings', { cabinModes: { [c.cue]: sel.value } });
    g.append(n, sel);
  });
}
// ---------- Gleitpfad im Anflug (Seitenansicht) ----------
/**
 * Seitenansicht: Bahn rechts, 3°-Soll-Pfad grau gestrichelt mit Toleranzband, die bisher geflogene Spur grün,
 * das eigene Flugzeug als weißes Dreieck (wie auf der Karte) – geneigt wie der aktuelle Sinkwinkel. Höhen sind überhöht gezeichnet,
 * sonst wäre der Pfad fast flach.
 */
function glideSvg(g, hist, noPlane) {
  const W = 340, H = 130, gy = 108, thrX = 292, leftX = 14, rwyEnd = 334;
  const maxNm = 5.5, ftPerNm = 6076.12;
  const tan = Math.tan(g.pathDeg * Math.PI / 180);
  const pathTop = 50 + maxNm * ftPerNm * tan;
  const maxH = Math.max(pathTop * 1.15, g.heightFt + 250);
  const kx = (thrX - leftX) / maxNm, ky = (gy - 8) / maxH;
  const X = nm => thrX - Math.max(-0.4, Math.min(maxNm, nm)) * kx;
  const Y = ft => gy - Math.max(-60, Math.min(maxH, ft)) * ky;
  const pathAt = (nm, deg) => 50 + Math.max(0, nm) * ftPerNm * Math.tan(deg * Math.PI / 180);
  const f = v => Number(v).toFixed(1);
  const p = [];
  p.push(`<svg viewBox="0 0 ${W} ${H}" xmlns="http://www.w3.org/2000/svg" role="img">`);
  // Toleranzband (± 0,7°) und Pfad
  p.push(`<polygon points="${f(X(0))},${f(Y(50))} ${f(X(maxNm))},${f(Y(pathAt(maxNm, g.pathDeg + 0.7)))} ${f(X(maxNm))},${f(Y(pathAt(maxNm, g.pathDeg - 0.7)))}" fill="rgba(63,214,138,.10)"/>`);
  p.push(`<line x1="${f(X(0))}" y1="${f(Y(50))}" x2="${f(X(maxNm))}" y2="${f(Y(pathAt(maxNm, g.pathDeg)))}" stroke="#9aa4b2" stroke-width="1.3" stroke-dasharray="7 5"/>`);
  // Boden, Bahn, Schwelle
  p.push(`<line x1="4" y1="${gy}" x2="${W - 2}" y2="${gy}" stroke="#3a404a"/>`);
  p.push(`<rect x="${thrX}" y="${gy - 3}" width="${rwyEnd - thrX}" height="5" rx="1" fill="#e7e9ec"/>`);
  p.push(`<line x1="${thrX}" y1="${gy - 9}" x2="${thrX}" y2="${gy + 6}" stroke="#e7e9ec" stroke-width="2"/>`);
  // NM-Marken
  for (let nm = 1; nm <= 5; nm++) {
    p.push(`<line x1="${f(X(nm))}" y1="${gy}" x2="${f(X(nm))}" y2="${gy + 4}" stroke="#5d6573"/>`);
    if (nm % 2 === 1 || nm === 4) p.push(`<text x="${f(X(nm))}" y="${gy + 16}" font-size="10" fill="#8b93a0" text-anchor="middle" font-family="Segoe UI, system-ui, sans-serif">${nm}</text>`);
  }
  p.push(`<text x="${thrX}" y="${gy + 16}" font-size="10" fill="#8b93a0" text-anchor="middle" font-family="Segoe UI, system-ui, sans-serif">THR</text>`);
  // Bisher geflogene Spur (grün), bis zum Flugzeug
  if (hist && hist.length > 1) {
    p.push(`<polyline points="${hist.map(h => f(X(h[0])) + ',' + f(Y(h[1]))).join(' ')}" fill="none" stroke="#3fd68a" stroke-width="2.2" stroke-linejoin="round" stroke-linecap="round"/>`);
  }
  if (noPlane) { p.push('</svg>'); return p.join(''); }
  // Flugzeug: weißes Dreieck, geneigt wie der Sinkwinkel (in der überhöhten Darstellung)
  const ax = X(g.distanceNm), ay = Y(g.heightFt);
  const slope = Math.tan(g.flightPathDeg * Math.PI / 180) * ftPerNm * ky / kx;
  const rot = Math.max(-60, Math.min(60, Math.atan(slope) * 180 / Math.PI));
  // Lot vom Flugzeug auf den Pfad
  p.push(`<line x1="${f(ax)}" y1="${f(ay)}" x2="${f(ax)}" y2="${f(Y(g.targetFt))}" stroke="#f2b43c" stroke-width="1.2" stroke-dasharray="2 2"/>`);
  p.push(`<g transform="translate(${f(ax)},${f(ay)}) rotate(${f(rot)})"><polygon points="13,0 -9,-8 -4,0 -9,8" fill="#ffffff" stroke="#0c0e11" stroke-width="1.2"/></g>`);
  p.push('</svg>');
  return p.join('');
}
let glideRunwayKey = '', glideHist = [];
function updateGlide(g) {
  const box = $('glide');
  if (!g) { box.classList.remove('show'); glideRunwayKey = ''; glideHist = []; return; }
  box.classList.add('show');
  const key = g.airport + ' ' + g.runway;
  if (key !== glideRunwayKey) {
    glideRunwayKey = key; glideHist = [];
    $('glideTitle').textContent = `${t('Gleitpfad')} · ${g.airport} ${g.runway}`;
  }
  // Spur: ein Punkt pro neuer Position; wieder weiter weg (Durchstarten, neuer Anflug) beginnt sie neu
  const last = glideHist[glideHist.length - 1];
  if (last && g.distanceNm > last[0] + 0.3) glideHist = [];
  if (!last || last[0] !== g.distanceNm || last[1] !== g.heightFt) glideHist.push([g.distanceNm, g.heightFt]);
  if (glideHist.length > 900) glideHist.splice(0, glideHist.length - 900);
  const dev = $('glideDev');
  dev.className = 'gd l' + g.level;
  dev.textContent = g.level === 0 ? t('auf dem Pfad')
    : g.deviationFt > 0 ? t('{0} ft zu hoch', de(Math.abs(g.deviationFt))) : t('{0} ft zu tief', de(Math.abs(g.deviationFt)));
  $('glidePic').innerHTML = glideSvg(g, glideHist);
  $('glideTarget').innerHTML = `${escHtml(t('Soll'))} <b>${de(g.targetFt)} ft</b>`;
  $('glideIs').innerHTML = `${escHtml(t('Ist'))} <b>${de(g.heightFt)} ft</b>`;
  $('glideVs').innerHTML = `${escHtml(t('Sinkrate für Pfad'))} <b>${de(g.requiredVsFpm)} fpm</b>`;
}
/** Gespeichertes Anflugprofil als Seitenansicht (wie die Live-Anzeige, ohne Flugzeug). */
function profileSvg(profile) {
  const last = profile[profile.length - 1];
  const g = { pathDeg: 3, distanceNm: last[0], heightFt: last[1], targetFt: 0, flightPathDeg: 0 };
  return glideSvg(g, profile, true);
}

// ---------- Bild zum Teilen (Logbuch) ----------
/** Strecke als Linienzug, eingepasst in ein Rechteck (einfache Projektion – für ein Bild genügt das). */
function routeSvgPath(segs, x0, y0, w, h) {
  const pts = segs.flat();
  if (pts.length < 2) return null;
  let minLat = Infinity, maxLat = -Infinity, minLon = Infinity, maxLon = -Infinity;
  pts.forEach(([la, lo]) => { minLat = Math.min(minLat, la); maxLat = Math.max(maxLat, la); minLon = Math.min(minLon, lo); maxLon = Math.max(maxLon, lo); });
  const k = Math.cos((minLat + maxLat) / 2 * Math.PI / 180);
  const spanX = Math.max(1e-4, (maxLon - minLon) * k), spanY = Math.max(1e-4, maxLat - minLat);
  const sc = Math.min(w / spanX, h / spanY) * 0.88;
  const cx = x0 + w / 2, cy = y0 + h / 2, mLon = (minLon + maxLon) / 2, mLat = (minLat + maxLat) / 2;
  const P = ([la, lo]) => [cx + (lo - mLon) * k * sc, cy - (la - mLat) * sc];
  const f = v => v.toFixed(1);
  const lines = segs.filter(sg => sg.length > 1).map(sg =>
    `<polyline points="${sg.map(pt => P(pt).map(f).join(',')).join(' ')}" fill="none" stroke="#3fd68a" stroke-width="3" stroke-linejoin="round" stroke-linecap="round"/>`).join('');
  return { lines, start: P(pts[0]), end: P(pts[pts.length - 1]) };
}
/** Teilen-Bild (1200 × 675) als SVG-Text: Strecke, Kennzahlen, Bewertung, Anflug und Bahn. */
function shareSvg(f) {
  const e = f.entry, W = 1200, H = 675;
  const font = 'font-family="Segoe UI, -apple-system, Helvetica, Arial, sans-serif"';
  const T = (x, y, txt, size, color, weight, anchor) =>
    `<text x="${x}" y="${y}" ${font} font-size="${size}" fill="${color}" font-weight="${weight || 400}" text-anchor="${anchor || 'start'}">${escHtml(txt)}</text>`;
  const p = [`<svg xmlns="http://www.w3.org/2000/svg" width="${W}" height="${H}" viewBox="0 0 ${W} ${H}">`];
  p.push(`<rect width="${W}" height="${H}" fill="#0c0e11"/>`);
  p.push(`<rect x="20" y="20" width="${W - 40}" height="${H - 40}" rx="18" fill="#12151A" stroke="#262b33"/>`);
  // Kopf
  p.push(T(56, 84, lbRoute(e), 40, '#e7e9ec', 600));
  p.push(T(56, 116, [e.aircraft, fmtDate(e.date), e.flight].filter(Boolean).join(' · '), 18, '#8b93a0'));
  p.push(T(W - 56, 80, 'Flarelog', 22, '#3fd68a', 600, 'end'));
  p.push(T(W - 56, 104, 'ACARS for Aerofly FS 4', 13, '#5d6573', 400, 'end'));
  // Strecke
  p.push(`<rect x="56" y="140" width="600" height="300" rx="12" fill="#0f1216" stroke="#1f242b"/>`);
  const segs = (f.track || []).map(sg => sg.map(pt => [pt[0], pt[1]])).filter(sg => sg.length);
  const rt = routeSvgPath(segs, 76, 160, 560, 260);
  if (rt) {
    p.push(rt.lines);
    p.push(`<circle cx="${rt.start[0].toFixed(1)}" cy="${rt.start[1].toFixed(1)}" r="6" fill="#0c0e11" stroke="#3fd68a" stroke-width="3"/>`);
    p.push(`<circle cx="${rt.end[0].toFixed(1)}" cy="${rt.end[1].toFixed(1)}" r="6" fill="#3fd68a"/>`);
    if (e.origin) p.push(T(rt.start[0] + 10, rt.start[1] - 10, e.origin, 15, '#e7e9ec', 600));
    if (e.destination && e.destination !== e.origin) p.push(T(rt.end[0] + 10, rt.end[1] - 10, e.destination, 15, '#e7e9ec', 600));
  }
  // Kennzahlen
  const rc = rateClass(e.landingRateFpm), rateColor = rc === 'Good' ? '#3fd68a' : rc === 'Mediocre' ? '#f2b43c' : rc === 'Hard' ? '#e5484d' : '#e7e9ec';
  p.push(T(690, 168, t('Landerate').toUpperCase(), 13, '#8b93a0'));
  p.push(T(690, 222, e.landingRateFpm != null ? `${de(e.landingRateFpm)} fpm` : '–', 50, '#e7e9ec', 600));
  p.push(T(W - 56, 222, rateText(e.landingRateFpm), 26, rateColor, 600, 'end'));
  const stats = [[t('Flugzeit'), fmtHm(e.airMin)], [t('Blockzeit'), fmtHm(e.blockMin)],
    [t('Distanz'), e.distanceNm != null ? `${de(e.distanceNm)} nm` : '–'], [t('Max. Höhe'), f.maxAltFt != null ? fmtAlt(f.maxAltFt) : '–']];
  stats.forEach(([k, v], i) => {
    const x = 690 + (i % 2) * 232, y = 268 + Math.floor(i / 2) * 58;
    p.push(T(x, y, k.toUpperCase(), 12, '#8b93a0'));
    p.push(T(x, y + 26, v, 22, '#e7e9ec', 500));
  });
  if (f.opsGrade) {
    const lvl = (f.opsEvents || []).reduce((m, ev) => Math.max(m, ev.level || 0), 0);
    p.push(T(690, 404, t('Flugbetrieb').toUpperCase(), 12, '#8b93a0'));
    p.push(T(690, 432, f.opsGrade, 22, lvl >= 2 ? '#e5484d' : lvl === 1 ? '#f2b43c' : '#3fd68a', 600));
  }
  // Anflug und Bahn
  const rl = f.runwayLanding;
  const nest = (svg, x, y, w, h) => svg.replace('<svg ', `<svg x="${x}" y="${y}" width="${w}" height="${h}" preserveAspectRatio="xMidYMid meet" `);
  if (rl && Array.isArray(rl.profile) && rl.profile.length > 3) {
    p.push(T(56, 478, `${t('Anflug').toUpperCase()} · ${e.destination || ''} ${rl.runway}`, 13, '#8b93a0'));
    p.push(nest(profileSvg(rl.profile), 46, 488, 560, 150));
  }
  if (rl) {
    p.push(T(690, 478, `${t('Landung auf Bahn {0}', rl.runway).toUpperCase()}`, 13, '#8b93a0'));
    p.push(nest(rwySketch(rl), 680, 492, 464, 110));
    p.push(T(690, 628, `TD ${de(rl.touchdownM)} m · ${sideText(rl.centerlineOffsetM)}` + (rl.thresholdHeightFt != null ? ` · ${t('Über Schwelle')} ${de(rl.thresholdHeightFt)} ft` : ''), 14, '#8b93a0'));
  }
  p.push('</svg>');
  return p.join('');
}
let lbShareData = null;
async function shareFlight() {
  const f = lbShareData;
  if (!f) return;
  const svg = shareSvg(f);
  const e = f.entry;
  const name = [(e.date || '').slice(0, 10), e.origin, e.destination].filter(Boolean).join('_') || 'flight';
  try {
    const img = new Image();
    await new Promise((ok, fail) => { img.onload = ok; img.onerror = fail; img.src = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svg); });
    const c = document.createElement('canvas'); c.width = 1200; c.height = 675;
    c.getContext('2d').drawImage(img, 0, 0);
    const png = c.toDataURL('image/png');
    const res = await api('/api/share-image', { name, png });
    let copied = false;
    try {
      const blob = await new Promise(ok => c.toBlob(ok, 'image/png'));
      if (blob && navigator.clipboard && window.ClipboardItem) {
        await navigator.clipboard.write([new ClipboardItem({ 'image/png': blob })]);
        copied = true;
      }
    } catch (_) { /* Zwischenablage nicht erlaubt – das gespeicherte Bild reicht */ }
    snack(res.ok ? (copied ? t('Bild gespeichert und in die Zwischenablage kopiert.') : t('Bild gespeichert.')) : res.message, res.ok);
  } catch (_) {
    // Falls das Umwandeln in PNG nicht geht (manche Browser-Engines): das Bild als SVG speichern
    const res = await api('/api/share-image', { name, svg });
    snack(res.ok ? t('Bild gespeichert.') : res.message, res.ok);
  }
}
// ---------- 3D-Ansicht im Logbuch ----------
// Bibliotheken werden erst beim ersten Klick auf „3D“ geladen (MapLibre für Karte und Gelände, deck.gl für den Flugweg).
const LIB3D = {
  css: 'https://unpkg.com/maplibre-gl@4.7.1/dist/maplibre-gl.css',
  maplibre: 'https://unpkg.com/maplibre-gl@4.7.1/dist/maplibre-gl.js',
  deck: 'https://unpkg.com/deck.gl@9.0.38/dist.min.js',
};
// Höhendaten: AWS Open Data „Terrain Tiles“ (frei, ohne Konto)
const DEM_TILES = 'https://s3.amazonaws.com/elevation-tiles-prod/terrarium/{z}/{x}/{y}.png';
// Satellitenbild: EOxCloudless (Sentinel-2) – frei für nicht-kommerzielle Nutzung mit Quellenangabe, ca. 10 m Auflösung
const SAT_TILES = 'https://tiles.maps.eox.at/wmts/1.0.0/s2cloudless-2024_3857/default/g/{z}/{y}/{x}.jpg';
const SAT_ATTRIBUTION = '<a href="https://cloudless.eox.at" target="_blank">EOxCloudless</a> by EOX IT Services GmbH (Contains modified Copernicus Sentinel data 2024)';
const FT_TO_M = 0.3048;
let lib3dPromise = null, map3d = null, deck3d = null, flight3d = null;
const v3d = { terrain: false, ex: 3, sat: true };
/**
 * Überhöhung passend zum Flug: Maßstabsgetreu wirkt ein langer Flug fast flach (5.000 ft auf 120 NM sind ein Strich).
 * Gewählt wird die kleinste Stufe, bei der die Höhe mindestens 4 % der Flugstrecke ausmacht.
 */
function autoExaggeration(f) {
  const all = (f.track || []).flat();
  if (all.length < 2) return 1;
  const lats = all.map(pt => pt[0]), lons = all.map(pt => pt[1]);
  const midLat = (Math.min(...lats) + Math.max(...lats)) / 2;
  const spanM = Math.max((Math.max(...lats) - Math.min(...lats)) * 111195,
    (Math.max(...lons) - Math.min(...lons)) * 111195 * Math.cos(midLat * Math.PI / 180), 1000);
  const alts = all.map(pt => pt[2] || 0);
  const heightM = Math.max(30, (Math.max(...alts) - Math.min(...alts)) * FT_TO_M);
  for (const ex of [1, 3, 10]) if (heightM * ex >= 0.04 * spanM) return ex;
  return 10;
}
function loadScript(src) {
  return new Promise((ok, fail) => {
    const sc = document.createElement('script');
    sc.src = src; sc.onload = ok; sc.onerror = () => fail(new Error(src));
    document.head.appendChild(sc);
  });
}
function loadLib3d() {
  if (!lib3dPromise) {
    lib3dPromise = (async () => {
      if (!document.querySelector('link[data-lib3d]')) {
        const l = document.createElement('link'); l.rel = 'stylesheet'; l.href = LIB3D.css; l.dataset.lib3d = '1';
        document.head.appendChild(l);
      }
      if (!window.maplibregl) await loadScript(LIB3D.maplibre);
      if (!window.deck) await loadScript(LIB3D.deck);
    })().catch(err => { lib3dPromise = null; throw err; });
  }
  return lib3dPromise;
}
/** Flugweg-Ebenen: Linie in Flughöhe, ohne Gelände ein „Vorhang“ bis zum Boden, Start und Ziel beschriftet. */
function layers3d() {
  const f = flight3d, e = f.entry, ex = v3d.ex, terrain = v3d.terrain;
  const segs = (f.track || []).filter(sg => sg.length);
  const all = segs.flat();
  if (!all.length) return [];
  // Ohne Gelände liegt die Karte auf Höhe des tiefsten Punkts (≈ Platzhöhe), mit Gelände gilt die echte Höhe über NN.
  const base = terrain ? 0 : Math.min(...all.map(pt => pt[2] || 0)) * FT_TO_M;
  const z = pt => Math.max(0, (pt[2] || 0) * FT_TO_M - base) * ex;
  const paths = segs.filter(sg => sg.length > 1).map(sg => ({ path: sg.map(pt => [pt[1], pt[0], z(pt)]) }));
  const curtain = [];
  if (!terrain) {
    const step = Math.max(1, Math.round(all.length / 500));
    all.forEach((pt, i) => { if (i % step === 0) curtain.push({ from: [pt[1], pt[0], z(pt)], to: [pt[1], pt[0], 0] }); });
  }
  const first = all[0], last = all[all.length - 1];
  const ends = [{ pos: [first[1], first[0], z(first)], name: e.origin }, { pos: [last[1], last[0], z(last)], name: e.destination !== e.origin ? e.destination : null }];
  return [
    new deck.LineLayer({ id: 'curtain', data: curtain, getSourcePosition: d => d.from, getTargetPosition: d => d.to,
      getColor: [63, 214, 138, 55], getWidth: 1, widthUnits: 'pixels' }),
    new deck.PathLayer({ id: 'path', data: paths, getPath: d => d.path, getColor: [63, 214, 138], getWidth: 3,
      widthUnits: 'pixels', billboard: true, jointRounded: true, capRounded: true }),
    new deck.ScatterplotLayer({ id: 'ends', data: ends, getPosition: d => d.pos, getRadius: 6, radiusUnits: 'pixels',
      getFillColor: [255, 255, 255], stroked: true, getLineColor: [12, 14, 17], getLineWidth: 1.5, lineWidthUnits: 'pixels', billboard: true }),
    new deck.TextLayer({ id: 'labels', data: ends.filter(d => d.name), getPosition: d => d.pos, getText: d => d.name,
      getColor: [231, 233, 236], getSize: 13, getPixelOffset: [0, -18], fontFamily: 'Segoe UI, -apple-system, Helvetica, sans-serif',
      fontWeight: 600, billboard: true, background: true, getBackgroundColor: [18, 21, 26, 220], backgroundPadding: [5, 3] }),
  ];
}
function applyTerrain3d() {
  if (!map3d) return;
  if (v3d.terrain) {
    // Getrennte Quellen für Relief und Schattierung (so empfiehlt es MapLibre)
    if (!map3d.getSource('dem')) map3d.addSource('dem', { type: 'raster-dem', tiles: [DEM_TILES], tileSize: 256, encoding: 'terrarium', maxzoom: 15,
      attribution: 'Terrain: Mapzen, AWS Open Data' });
    if (!map3d.getSource('demHill')) map3d.addSource('demHill', { type: 'raster-dem', tiles: [DEM_TILES], tileSize: 256, encoding: 'terrarium', maxzoom: 15 });
    if (!map3d.getLayer('hill')) map3d.addLayer({ id: 'hill', type: 'hillshade', source: 'demHill',
      paint: { 'hillshade-shadow-color': '#000000', 'hillshade-highlight-color': '#4a525e', 'hillshade-accent-color': '#000000', 'hillshade-exaggeration': 0.45 } });
    map3d.setTerrain({ source: 'dem', exaggeration: v3d.ex });
  } else {
    map3d.setTerrain(null);
    if (map3d.getLayer('hill')) map3d.removeLayer('hill');
  }
  if (map3d.getLayer('osm')) map3d.setLayoutProperty('osm', 'visibility', v3d.sat ? 'none' : 'visible');
  if (map3d.getLayer('sat')) map3d.setLayoutProperty('sat', 'visibility', v3d.sat ? 'visible' : 'none');
  if (deck3d) deck3d.setProps({ layers: layers3d() });
  $('btn3dSat').classList.toggle('on', v3d.sat);
  $('btn3dTerrain').classList.toggle('on', v3d.terrain);
  document.querySelectorAll('#lb3dBar [data-ex]').forEach(b => b.classList.toggle('on', +b.dataset.ex === v3d.ex));
}
function close3d() {
  $('lb3d').classList.remove('show'); $('btn3d').classList.remove('on'); $('btn3d').textContent = '3D';
  if (map3d) { try { map3d.remove(); } catch (_) {} }
  map3d = null; deck3d = null;
}
async function open3d() {
  const f = lbShareData;
  if (!f) return;
  if (flight3d !== f) v3d.ex = autoExaggeration(f);
  flight3d = f;
  const msg = $('lb3dMsg');
  $('lb3d').classList.add('show'); $('btn3d').classList.add('on'); $('btn3d').textContent = '2D';
  msg.style.display = 'flex'; msg.textContent = t('3D-Ansicht wird geladen …');
  try { await loadLib3d(); }
  catch (_) { msg.textContent = t('Die 3D-Ansicht braucht eine Internetverbindung (Karten- und 3D-Bibliothek).'); return; }
  if (flight3d !== f || !$('lb3d').classList.contains('show')) return;   // inzwischen geschlossen oder anderer Flug
  const all = (f.track || []).flat();
  if (all.length < 2) { msg.textContent = t('Für diesen Flug gibt es keinen Flugweg.'); return; }
  if (map3d) { try { map3d.remove(); } catch (_) {} map3d = null; }
  // Blickrichtung: quer zur Hauptrichtung des Flugs – so sieht man das Höhenprofil von der Seite
  const p0 = all[0];
  let far = p0, farD = -1;
  all.forEach(pt => { const d = (pt[0] - p0[0]) ** 2 + ((pt[1] - p0[1]) * Math.cos(p0[0] * Math.PI / 180)) ** 2; if (d > farD) { farD = d; far = pt; } });
  const brg = Math.atan2((far[1] - p0[1]) * Math.cos(p0[0] * Math.PI / 180), far[0] - p0[0]) * 180 / Math.PI;
  const lats = all.map(pt => pt[0]), lons = all.map(pt => pt[1]);
  const bounds = [[Math.min(...lons), Math.min(...lats)], [Math.max(...lons), Math.max(...lats)]];
  try {
    map3d = new maplibregl.Map({
      container: 'lb3dMap',
      style: {
        version: 8,
        // Himmel und Horizont (MapLibre zeichnet sie bei schräger Ansicht über dem Horizont)
        sky: { 'sky-color': '#13202f', 'horizon-color': '#2c3e54', 'fog-color': '#1a2533',
          'sky-horizon-blend': 0.7, 'horizon-fog-blend': 0.5, 'fog-ground-blend': 0.85, 'atmosphere-blend': 0 },
        sources: {
          osm: { type: 'raster', tiles: ['https://tile.openstreetmap.org/{z}/{x}/{y}.png'], tileSize: 256, maxzoom: 19,
            attribution: '&copy; OpenStreetMap-Mitwirkende' },
          sat: { type: 'raster', tiles: [SAT_TILES], tileSize: 256, maxzoom: 14, attribution: SAT_ATTRIBUTION },
        },
        // Dunkle Karte wie in 2D: Helligkeit umgekehrt, Farbton zurückgedreht, entsättigt
        layers: [
          { id: 'bg', type: 'background', paint: { 'background-color': '#0b0d10' } },
          { id: 'osm', type: 'raster', source: 'osm', layout: { visibility: v3d.sat ? 'none' : 'visible' },
            paint: { 'raster-brightness-min': 0.82, 'raster-brightness-max': 0,
            'raster-hue-rotate': 180, 'raster-saturation': -0.65, 'raster-contrast': -0.08 } },
          { id: 'sat', type: 'raster', source: 'sat', layout: { visibility: v3d.sat ? 'visible' : 'none' },
            paint: { 'raster-brightness-max': 0.85, 'raster-saturation': -0.1 } },
        ],
      },
      bounds, fitBoundsOptions: { padding: 70 },
      maxPitch: 80, attributionControl: false,
    });
  } catch (_) {
    msg.textContent = t('Die 3D-Ansicht konnte nicht gestartet werden (Grafik/WebGL nicht verfügbar).');
    map3d = null; return;
  }
  map3d.addControl(new maplibregl.NavigationControl({ visualizePitch: true }), 'top-left');
  // Quellenangaben oben links unter den Zoom-Knöpfen – unten liegt die Bedienleiste
  map3d.addControl(new maplibregl.AttributionControl({ compact: true }), 'top-left');
  deck3d = new deck.MapboxOverlay({ interleaved: true, layers: layers3d() });
  map3d.addControl(deck3d);
  map3d.on('load', () => {
    msg.style.display = 'none';
    applyTerrain3d();
    const cam = map3d.cameraForBounds(bounds, { padding: 80, bearing: brg - 90 });
    map3d.jumpTo({ center: cam ? cam.center : map3d.getCenter(), zoom: cam ? cam.zoom + 0.5 : map3d.getZoom(), bearing: brg - 90, pitch: 62 });
  });
}
$('btn3d').onclick = () => { if ($('lb3d').classList.contains('show')) close3d(); else open3d(); };
$('btn3dTerrain').onclick = () => { v3d.terrain = !v3d.terrain; applyTerrain3d(); };
$('btn3dSat').onclick = () => { v3d.sat = !v3d.sat; applyTerrain3d(); };
document.querySelectorAll('#lb3dBar [data-ex]').forEach(b => b.onclick = () => { v3d.ex = +b.dataset.ex; applyTerrain3d(); });
// Die 2D-Karte darunter soll Maus und Mausrad der 3D-Ansicht nicht mitbekommen
['mousedown', 'mouseup', 'click', 'dblclick', 'wheel', 'touchstart', 'pointerdown', 'contextmenu'].forEach(ev =>
  $('lb3d').addEventListener(ev, e2 => e2.stopPropagation()));
$('btn3d').addEventListener('mousedown', e2 => e2.stopPropagation());
$('btn3d').addEventListener('dblclick', e2 => e2.stopPropagation());
// ---------- Logbuch ----------
let lbEntries = [], lbMap = null, lbLayer = null;
async function api(path, body) {
  try {
    const r = await fetch(path, { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Acars': '1' },
      body: JSON.stringify(body ?? {}) });
    return await r.json();
  } catch (e) { return { ok: false, message: t('Keine Verbindung zu Flarelog') }; }
}
function fmtHm(min) {
  if (min == null) return '–';
  const m = Math.round(min);
  return `${Math.floor(m / 60)}:${String(m % 60).padStart(2, '0')}`;
}
function fmtDate(iso) {
  const d = new Date(iso);
  if (isNaN(d)) return '';
  return d.toLocaleDateString(LANG === 'en' ? 'en-GB' : 'de-DE', { day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'UTC' })
    + ' ' + d.toLocaleTimeString('de-DE', { hour: '2-digit', minute: '2-digit', timeZone: 'UTC' }) + ' UTC';
}
// Bewertung aus der Landerate – gleiche Stufen wie im Bericht, aber immer in der eingestellten Sprache
// (ältere Berichte haben die Bewertung in der Sprache gespeichert, in der sie aufgezeichnet wurden).
function rateText(fpm) {
  if (fpm == null) return '–';
  return fpm >= -60 ? t('sehr weich') : fpm >= -240 ? t('gut') : fpm >= -400 ? t('fest') : fpm >= -600 ? t('hart') : t('sehr hart');
}
// --- Flugbetrieb und Bahnskizze ---
const escHtml = x => String(x).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);
/** Bewertung und Abweichungen in einen Container schreiben (leer, wenn es keine Auswertung gibt). */
function fillOps(box, grade, events, withLabel) {
  box.innerHTML = '';
  if (!grade) return;
  const lvl = (events || []).reduce((m, e) => Math.max(m, e.level || 0), 0);
  const head = document.createElement('div');
  if (withLabel) {
    const l = document.createElement('label'); l.textContent = t('Flugbetrieb');
    box.appendChild(l);
  } else {
    const l = document.createElement('span'); l.className = 'sub'; l.textContent = t('Flugbetrieb') + ': ';
    head.appendChild(l);
  }
  const g = document.createElement('span');
  g.className = 'grade ' + (lvl >= 2 ? 'Hard' : lvl === 1 ? 'Mediocre' : 'Good');
  g.textContent = grade;
  head.appendChild(g);
  box.appendChild(head);
  (events || []).forEach(e => {
    const d = document.createElement('div');
    d.className = 'oe' + (e.level >= 2 ? ' l2' : '');
    d.textContent = e.text;
    box.appendChild(d);
  });
}
/** Seitlicher Abstand als Text: „2,3 m links“ bzw. „auf der Mittellinie“. */
function sideText(m) {
  if (Math.abs(m) < 0.5) return t('auf der Mittellinie');
  return `${de(Math.abs(m), 1)} m ` + (m > 0 ? t('rechts') : t('links'));
}
/**
 * Draufsicht auf die Landebahn (Landerichtung von links nach rechts): Landestrecke, versetzte Schwelle, Aufsetzzone,
 * Verlauf (gestrichelt in der Luft, durchgezogen am Boden), Aufsetzpunkt und wo das Flugzeug unter 30 kt war.
 * Seitlich überhöht – sonst wäre die Bahn nur einen Strich breit.
 */
function rwySketch(r) {
  const W = 320, H = 92, cy = 38, half = 11, padL = 10, padR = 10;
  const lda = Math.max(100, r.landingDistanceM), disp = Math.max(0, r.displacedM || 0);
  const xMin = -disp - Math.min(350, lda * 0.15), xMax = lda + Math.min(80, lda * 0.03);
  const sx = (W - padL - padR) / (xMax - xMin);
  const X = m => padL + (Math.min(xMax, Math.max(xMin, m)) - xMin) * sx;
  const k = half / Math.max(5, (r.widthM || 45) / 2);
  const Y = c => Math.min(H - 22, Math.max(4, cy + c * k));
  const f = v => Number(v).toFixed(1);
  const parts = [];
  parts.push(`<svg viewBox="0 0 ${W} ${H}" xmlns="http://www.w3.org/2000/svg" role="img">`);
  // Bahn
  parts.push(`<rect x="${f(X(-disp))}" y="${cy - half}" width="${f(X(lda) - X(-disp))}" height="${half * 2}" rx="1.5" fill="#262b33" stroke="#323843"/>`);
  if (disp > 0) parts.push(`<rect x="${f(X(-disp))}" y="${cy - half}" width="${f(X(0) - X(-disp))}" height="${half * 2}" fill="#1c2027"/>`);
  // Aufsetzzone
  parts.push(`<rect x="${f(X(0))}" y="${cy - half}" width="${f(X(r.touchdownZoneM) - X(0))}" height="${half * 2}" fill="rgba(63,214,138,.13)"/>`);
  // Schwelle und Mittellinie
  parts.push(`<line x1="${f(X(0))}" y1="${cy - half + 1}" x2="${f(X(0))}" y2="${cy + half - 1}" stroke="#e7e9ec" stroke-width="2.5"/>`);
  parts.push(`<line x1="${f(X(0) + 4)}" y1="${cy}" x2="${f(X(lda) - 3)}" y2="${cy}" stroke="#5d6573" stroke-width="1" stroke-dasharray="6 5"/>`);
  // Verlauf
  const pts = (r.path || []);
  const air = pts.filter(p => p[2] === 1), gnd = pts.filter(p => p[2] === 0);
  const line = (arr, style) => arr.length > 1
    ? `<polyline points="${arr.map(p => f(X(p[0])) + ',' + f(Y(p[1]))).join(' ')}" fill="none" ${style}/>` : '';
  // Luftteil bis zum Aufsetzpunkt verbinden
  if (air.length && gnd.length) air.push(gnd[0]);
  parts.push(line(air, 'stroke="#9aa4b2" stroke-width="1.5" stroke-dasharray="3 3"'));
  parts.push(line(gnd, 'stroke="#3fd68a" stroke-width="2"'));
  // Unter 30 kt
  if (r.slowedM != null) {
    const sxp = X(r.slowedM);
    parts.push(`<line x1="${f(sxp)}" y1="${cy - half - 3}" x2="${f(sxp)}" y2="${cy + half + 3}" stroke="#f2b43c" stroke-width="1.5"/>`);
  }
  // Aufsetzpunkt
  const tx = X(r.touchdownM), ty = Y(r.centerlineOffsetM);
  parts.push(`<circle cx="${f(tx)}" cy="${f(ty)}" r="4.5" fill="#3fd68a" stroke="#0c0e11" stroke-width="1.5"/>`);
  // Beschriftung
  const lab = (x, y, txt, anchor, color) =>
    `<text x="${f(x)}" y="${y}" font-size="10.5" fill="${color || '#8b93a0'}" text-anchor="${anchor}" font-family="Segoe UI, system-ui, sans-serif">${escHtml(txt)}</text>`;
  parts.push(lab(X(-disp) + 2, cy - half - 5, r.runway, 'start', '#e7e9ec'));
  const tdTxt = `TD ${de(r.touchdownM)} m`;
  const tdAnchor = tx < 60 ? 'start' : tx > W - 60 ? 'end' : 'middle';
  parts.push(lab(tdAnchor === 'start' ? Math.max(2, tx - 4) : tdAnchor === 'end' ? Math.min(W - 2, tx + 4) : tx, cy + half + 16, tdTxt, tdAnchor, '#3fd68a'));
  if (r.remainingM != null) {
    const restTxt = t('Rest {0} m', de(r.remainingM));
    // Rechts unten, außer der Aufsetzpunkt steht schon dort – dann darunter.
    const clash = tdAnchor !== 'start' && tx > W - 150;
    parts.push(lab(W - 2, clash ? cy + half + 30 : cy + half + 16, restTxt, 'end', '#f2b43c'));
  }
  parts.push('</svg>');
  return parts.join('');
}
/** Bahnskizze mit Werten in einen Container schreiben (leer, wenn keine Bahn erkannt wurde). */
function fillRunway(box, r, withLabel) {
  box.innerHTML = '';
  if (!r) return;
  if (withLabel) {
    const l = document.createElement('label'); l.textContent = t('Landung auf Bahn {0}', r.runway);
    box.appendChild(l);
  }
  // Anflug von der Seite (gespeichertes Profil), darunter die Bahn von oben
  if (Array.isArray(r.profile) && r.profile.length > 3) {
    const pf = document.createElement('div');
    pf.innerHTML = profileSvg(r.profile);
    box.appendChild(pf);
  }
  const pic = document.createElement('div');
  pic.innerHTML = rwySketch(r);
  box.appendChild(pic);
  const rows = [
    [t('Aufsetzpunkt'), t('{0} m hinter der Schwelle', de(r.touchdownM)) + ` (${t('Zone')} ${de(r.touchdownZoneM)} m)`],
    [t('Mittellinie'), sideText(r.centerlineOffsetM)],
  ];
  if (r.thresholdHeightFt != null) rows.push([t('Über Schwelle'), `${de(r.thresholdHeightFt)} ft`]);
  if (r.remainingM != null) rows.push([t('Restbahn'), t('{0} m ab 30 kt', de(r.remainingM))]);
  const rv = document.createElement('div'); rv.className = 'rv num';
  rows.forEach(([k, v]) => {
    const a = document.createElement('span'); a.textContent = k;
    const b = document.createElement('b'); b.textContent = v; b.style.fontWeight = '500';
    rv.append(a, b);
  });
  box.appendChild(rv);
  const h = document.createElement('div'); h.className = 'hint'; h.style.wordBreak = 'normal';
  h.textContent = t('Seitlich überhöht dargestellt. Bahndaten: OurAirports – kleine Abweichungen zur Aerofly-Szenerie sind möglich.');
  box.appendChild(h);
}
function rateClass(fpm) { return fpm == null ? '' : fpm >= -240 ? 'Good' : fpm >= -400 ? 'Mediocre' : 'Hard'; }
let lbCurrent = null;
function lbRoute(e) { return `${e.origin ?? '····'} → ${e.destination ?? '····'}`; }
function renderLogbook() {
  const q = $('lbFilter').value.trim().toUpperCase();
  const list = q ? lbEntries.filter(e => [e.origin, e.destination, e.flight, e.aircraft, e.originName, e.destinationName]
    .some(v => (v || '').toUpperCase().includes(q))) : lbEntries;
  const box = $('lbRows');
  box.innerHTML = '';
  if (lbEntries.length === 0) {
    box.innerHTML = '<div class="hint">' + t('Noch keine Flüge. Nach jedem Flug erscheint er hier von selbst.') + '</div>';
    return;
  }
  $('lbCount').textContent = q ? t('{0} von {1} Flügen', list.length, lbEntries.length) : '';
  if (list.length === 0) { box.innerHTML = '<div class="hint">' + t('Kein Flug passt zur Suche.') + '</div>'; return; }
  list.forEach(e => {
    const el = document.createElement('div'); el.className = 'booking';
    const l1 = document.createElement('div'); l1.className = 'l1';
    const a = document.createElement('span'); a.textContent = lbRoute(e);
    if (!e.complete) { const p = document.createElement('span'); p.className = 'lb-part'; p.textContent = t('Teilbericht'); a.appendChild(p); }
    const d = document.createElement('span'); d.className = 'lb-date'; d.textContent = fmtDate(e.date);
    l1.append(a, d);
    const l2 = document.createElement('div'); l2.className = 'l2';
    const parts = [];
    if (e.flight) parts.push(e.flight);
    if (e.aircraft) parts.push(e.aircraft);
    if (e.airMin != null) parts.push(t('Flugzeit {0}', fmtHm(e.airMin)));
    if (e.distanceNm != null) parts.push(`${de(e.distanceNm)} nm`);
    l2.textContent = parts.join(' · ');
    if (e.landingRateFpm != null) {
      const r = document.createElement('span'); r.className = rateClass(e.landingRateFpm);
      r.textContent = (parts.length ? ' · ' : '') + `${de(e.landingRateFpm)} fpm`;
      l2.appendChild(r);
    }
    el.append(l1, l2);
    el.onclick = () => openFlight(e.id);
    box.appendChild(el);
  });
}
async function openLogbook() {
  $('lbDetail').style.display = 'none';
  $('lbList').style.display = 'block';
  $('logbookOverlay').classList.add('show');
  const res = await api('/api/logbook');
  if (!res.ok) { snack(res.message, false); return; }
  lbEntries = res.data.entries;
  const tt = res.data.totals;
  $('lbFlights').textContent = de(tt.flights);
  $('lbAir').textContent = fmtHm(tt.airMin);
  $('lbBlock').textContent = tt.blockFlights ? fmtHm(tt.blockMin) : '–';
  $('lbAirN').textContent = tt.airFlights < tt.flights ? t('aus {0} Flügen', tt.airFlights) : '';
  $('lbBlockN').textContent = tt.blockFlights < tt.flights ? t('aus {0} Flügen', tt.blockFlights) : '';
  $('lbDist').textContent = `${de(tt.distanceNm)} nm`;
  $('lbApts').textContent = de(tt.airports);
  $('lbRate').textContent = tt.avgLandingRateFpm != null ? `${de(tt.avgLandingRateFpm)} fpm` : '–';
  renderLogbook();
}
async function openFlight(id) {
  const res = await api('/api/logbook/flight', { id });
  if (!res.ok) { snack(res.message, false); return; }
  const f = res.data, e = f.entry;
  lbCurrent = e.id;
  lbShareData = f;
  close3d();
  $('lbList').style.display = 'none';
  $('lbDetail').style.display = 'flex';
  $('lbdTitle').textContent = lbRoute(e) + (e.flight ? ` · ${e.flight}` : '');
  $('lbdDate').textContent = fmtDate(e.date) + (e.aircraft ? ` · ${e.aircraft}` : '');
  const rows = [
    [t('Abflug'), [e.origin, e.originName].filter(Boolean).join(' ') || '–'],
    [t('Ziel'), [e.destination, e.destinationName].filter(Boolean).join(' ') || '–'],
    ['Block off / on (UTC)', `${f.blockOff ?? '–'} – ${f.blockOn ?? '–'}`],
    [t('Blockzeit'), fmtHm(e.blockMin)],
    [t('Flugzeit'), fmtHm(e.airMin)],
    [t('Distanz'), e.distanceNm != null ? `${de(e.distanceNm)} nm` : '–'],
    [t('Max. Höhe'), f.maxAltFt != null ? fmtAlt(f.maxAltFt) : '–'],
    [t('Bahnen'), `${f.depRwy ?? '–'} → ${f.arrRwy ?? '–'}`],
    [t('Landerate'), e.landingRateFpm != null ? `${de(e.landingRateFpm)} fpm` : '–', rateClass(e.landingRateFpm)],
    [t('Bewertung'), rateText(e.landingRateFpm), rateClass(e.landingRateFpm)],
    ['Groundspeed', f.touchdownGsKt != null ? `${de(f.touchdownGsKt)} kt` : '–'],
    ['Rollout', f.rolloutM != null ? `${de(f.rolloutM)} m` : '–'],
    ['Bounces', f.bounces != null ? de(f.bounces) : '–'],
    [t('Durchstarten'), de(f.goArounds ?? 0)],
  ];
  const sum = $('lbdSum'); sum.innerHTML = '';
  rows.forEach(([k, v, cls]) => {
    const d = document.createElement('div');
    const l = document.createElement('label'); l.textContent = k;
    const b = document.createElement('b'); b.textContent = v; if (cls) b.className = cls;
    d.append(l, b); sum.appendChild(d);
  });
  const opsBox = $('lbdOps'); opsBox.innerHTML = '';
  if (f.opsGrade) {
    const o = document.createElement('div'); o.className = 'field ops'; opsBox.appendChild(o);
    fillOps(o, f.opsGrade, f.opsEvents, true);
  }
  if (f.runwayLanding) {
    const w = document.createElement('div'); w.className = 'field rwy'; opsBox.appendChild(w);
    fillRunway(w, f.runwayLanding, true);
  }
  $('lbdRoute').textContent = f.route ? 'Route: ' + f.route : '';
  const ph = $('lbdPhases');
  ph.innerHTML = f.phases.length ? '' : '<div class="hint">–</div>';
  f.phases.forEach(p => {
    const d = document.createElement('div'); d.className = 'ev phase';
    const tm = document.createElement('time'); tm.textContent = p.time + ' UTC';
    const s = document.createElement('span'); s.textContent = p.text;
    d.append(tm, s); ph.appendChild(d);
  });
  const nb = $('lbdNotes'); nb.innerHTML = '';
  if (f.notes.length) {
    const fl = document.createElement('div'); fl.className = 'field';
    const l = document.createElement('label'); l.textContent = t('Hinweise');
    fl.appendChild(l);
    f.notes.forEach(n => { const h = document.createElement('div'); h.className = 'hint'; h.style.wordBreak = 'normal'; h.textContent = n; fl.appendChild(h); });
    nb.appendChild(fl);
  }
  if (!lbMap) {
    lbMap = L.map('lbMap', { zoomControl: true, attributionControl: true }).setView([51, 10], 5);
    L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', { maxZoom: 19, className: 'dark-tiles',
      attribution: '&copy; OpenStreetMap-Mitwirkende' }).addTo(lbMap);
  }
  lbMap.invalidateSize();
  if (lbLayer) lbLayer.remove();
  lbLayer = L.layerGroup().addTo(lbMap);
  const segs = f.track.map(seg => seg.map(p => [p[0], p[1]])).filter(seg => seg.length);
  const pts = segs.flat();
  if (pts.length > 1) {
    const line = L.polyline(segs, { color: '#3fd68a', weight: 3, opacity: .9 }).addTo(lbLayer);
    [[pts[0], e.origin], [pts[pts.length - 1], e.destination]].forEach(([pos, name]) => {
      const m = L.circleMarker(pos, { radius: 6, color: '#111', fillColor: '#f05a5a', fillOpacity: 1, weight: 1.5 }).addTo(lbLayer);
      if (name) m.bindTooltip(name, { permanent: true, direction: 'bottom', className: 'wpt-label apt' });
    });
    lbMap.fitBounds(line.getBounds(), { padding: [40, 40], maxZoom: 13 });
  } else if (pts.length === 1) { lbMap.setView(pts[0], 12); }
  setTimeout(() => lbMap.invalidateSize(), 50);
}
function closeLogbook() { close3d(); $('logbookOverlay').classList.remove('show'); }
$('navLogbook').onclick = openLogbook;
$('btnLbClose').onclick = closeLogbook;
$('btnLbClose2').onclick = closeLogbook;
$('btnLbBack').onclick = () => { close3d(); $('lbDetail').style.display = 'none'; $('lbList').style.display = 'block'; };
// input und keyup: manche Web-Ansichten (macOS) melden Eingaben verzögert oder nur eins von beiden.
['input', 'keyup', 'change', 'search'].forEach(ev => $('lbFilter').addEventListener(ev, renderLogbook));
$('btnLbShare').onclick = () => shareFlight();
$('btnLbDelete').onclick = async () => {
  if (!lbCurrent || !(await ask(t('Diesen Flug endgültig löschen? Der Bericht wird aus dem Berichtsordner entfernt.'), t('Löschen'), true))) return;
  const res = await api('/api/logbook/delete', { id: lbCurrent });
  snack(res.message, res.ok);
  if (res.ok) openLogbook();
};

applyLang('__LANG__');   // vom Server eingesetzt – kein Umschalten nach dem Laden
// Ein Bereich pro Symbol: Ein Klick links schließt die offene Ansicht und öffnet die neue; das Flugzeug-Symbol
// führt zurück zur Karte. Das markierte Symbol zeigt, wo man gerade ist.
const views = { overlay: 'navSettings', airlineOverlay: 'navAirline', weatherOverlay: 'navWeather',
  submitOverlay: 'navFlight', newsOverlay: 'navSettings', logbookOverlay: 'navLogbook' };
document.querySelectorAll('.rail .nav').forEach(n => n.addEventListener('click', () => {
  Object.keys(views).forEach(id => $(id).classList.remove('show'));
  // sofort markieren, ohne Zwischenzustand
  document.querySelectorAll('.rail .nav').forEach(x => x.classList.toggle('active', x === n));
}, true));
function markNav() {
  const open = Object.keys(views).find(id => $(id).classList.contains('show'));
  document.querySelectorAll('.rail .nav').forEach(n => n.classList.remove('active'));
  $(open ? views[open] : 'navFlight').classList.add('active');
}
Object.keys(views).forEach(id => new MutationObserver(markNav).observe($(id), { attributes: true, attributeFilter: ['class'] }));

// Abfragen nacheinander statt starr jede Sekunde – braucht eine Abfrage einmal länger, stauen sie sich nicht.
(async function loop() { try { await tick(); } finally { setTimeout(loop, 1000); } })();
tick();
</script>
</body>
</html>
""";
}
