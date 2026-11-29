namespace Darklands.CardMap;

/// <summary>
/// Writes the static viewer into a folder: index.html (the page and its script, no server needed: open it from disk) and
/// data.js (the map). Views: the card list with filters, a card's page (blocks with condition and status, exits as links,
/// reads and writes, notes, a small neighbourhood graph), a message file's page, a state item's page, the uncalled
/// methods, and search.
/// </summary>
public static class CardMapViewer
{
    public static void Write(CardMapDocument doc, string folder)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "data.js"), "window.CARDMAP = " + CardMapJson.Serialize(doc) + ";\n");
        File.WriteAllText(Path.Combine(folder, "index.html"), Page);
    }

    private const string Page = """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>Darklands card map</title>
<style>
:root { --bg:#f7f5f0; --fg:#222; --mute:#777; --line:#ddd; --ok:#2e7d32; --bad:#c62828; --mode:#6a1b9a; --maybe:#ef6c00; --none:#888; --link:#1565c0; }
* { box-sizing: border-box; }
body { margin:0; font:14px/1.45 system-ui, Segoe UI, sans-serif; background:var(--bg); color:var(--fg); }
header { display:flex; gap:16px; align-items:center; padding:8px 16px; background:#2b2b2b; color:#eee; position:sticky; top:0; z-index:2; }
header a { color:#eee; text-decoration:none; }
header a:hover { text-decoration:underline; }
header input { margin-left:auto; width:320px; padding:4px 8px; }
main { padding:12px 18px 40px; max-width:1400px; }
a { color:var(--link); }
table { border-collapse:collapse; width:100%; margin:6px 0 16px; background:#fff; }
th, td { border:1px solid var(--line); padding:3px 6px; vertical-align:top; text-align:left; }
th { background:#eee; position:sticky; top:42px; }
.tag { display:inline-block; padding:0 6px; margin:1px 2px; border-radius:8px; font-size:12px; background:#e0e0e0; }
.v-possible, .s-shown { color:var(--ok); }
.v-impossible, .s-impossible, .s-never-named { color:var(--bad); font-weight:600; }
.v-dormant { color:var(--bad); }
.v-mode-only, .s-mode-only { color:var(--mode); font-weight:600; }
.s-maybe { color:var(--maybe); }
.v-no-entry, .s-no-entry { color:var(--none); font-weight:600; }
.guard { font-family:Consolas, monospace; font-size:12px; display:block; }
.mono { font-family:Consolas, monospace; font-size:12px; }
.mute { color:var(--mute); }
.note { margin:2px 0; padding:2px 6px; border-left:3px solid #bbb; background:#fff; }
.note.DORMANT { border-color:var(--bad); } .note.BUG { border-color:var(--maybe); } .note.DIVERGENCE { border-color:var(--mode); }
.filters label { margin-right:14px; }
pre.block { white-space:pre-wrap; background:#fff; border:1px solid var(--line); padding:6px; margin:0; font-size:13px; }
svg text { font-size:11px; }
.graph { background:#fff; border:1px solid var(--line); }
details summary { cursor:pointer; }
</style>
</head>
<body>
<header>
  <b>Darklands card map</b>
  <a href="#/">Cards</a><a href="#/files">Message files</a><a href="#/states">World state</a><a href="#/uncalled">Uncalled code</a><a href="#/about">About</a>
  <input id="q" placeholder="Search cards, texts, state ..." autocomplete="off">
</header>
<main id="main"></main>
<script src="data.js"></script>
<script>
"use strict";
const D = window.CARDMAP;
const cards = new Map(D.Cards.map(c => [c.Number, c]));
const files = new Map(D.Files.map(f => [f.Name, f]));
const states = new Map(D.States.map(s => [s.Key, s]));
const $ = s => document.querySelector(s);
const esc = s => String(s ?? "").replace(/[&<>"']/g, ch => ({"&":"&amp;","<":"&lt;",">":"&gt;","\"":"&quot;","'":"&#39;"}[ch]));
const hex = n => "0x" + n.toString(16).toUpperCase().padStart(2, "0");
const key = f => String(f || "").toUpperCase().replace(/(\.MSG)+$/, "");
const cardLink = n => cards.has(n) ? `<a href="#/card/${n}">${hex(n)} ${esc(cards.get(n).Class)}</a>` : `<span class="mono">${hex(n)}</span>`;
const fileLink = f => files.has(key(f)) ? `<a href="#/file/${encodeURIComponent(key(f))}">${esc(f)}</a>` : esc(f);
const stateLink = k => states.has(k) ? `<a href="#/state/${encodeURIComponent(k)}">${esc(k)}</a>` : esc(k);
const verdict = v => `<span class="v-${esc(v)}">${esc(v)}</span>`;
const status = s => `<span class="s-${esc(s)}">${esc(s)}</span>`;
const src = at => at && at.File ? `<span class="mono mute">${esc(at.File.replace("src/Darklands.Cards/Scripts/", ""))}:${at.Line}</span>` : "";
const guards = gs => (gs || []).filter(g => g.Kind !== "loop").map(g =>
  `<span class="guard v-${esc(g.Verdict)}" title="${esc(g.Why)}">${g.Verdict === "possible" ? "" : "✗ "}${esc(g.Text)}${g.Why && g.Verdict !== "possible" ? ` <span class="mute">— ${esc(g.Why)}</span>` : ""}</span>`).join("");

function route() {
  const h = decodeURIComponent(location.hash.slice(1) || "/");
  const [, view, arg] = h.split("/");
  window.scrollTo(0, 0);
  if (view === "card") return cardPage(+arg);
  if (view === "file") return filePage(arg);
  if (view === "files") return filesPage();
  if (view === "state") return statePage(h.slice(7));
  if (view === "states") return statesPage();
  if (view === "uncalled") return uncalledPage();
  if (view === "search") return searchPage(h.slice(8));
  if (view === "about") return aboutPage();
  return cardsPage();
}

const FLAGS = [["has-unshown-blocks", "has never-shown blocks"], ["reads-place-flags", "reads place flags"], ["no-entry", "no known way in"],
  ["has-impossible-paths", "has impossible paths"], ["names-without-loading", "names a card without loading it"]];
function cardsPage() {
  const sel = JSON.parse(sessionStorage.getItem("cm-flags") || "[]");
  const text = sessionStorage.getItem("cm-text") || "";
  $("#main").innerHTML = `<h2>Cards (${D.Cards.length})</h2>
    <div class="filters">${FLAGS.map(([f, l]) => `<label><input type="checkbox" value="${f}" ${sel.includes(f) ? "checked" : ""}> ${l}</label>`).join("")}
    <input id="ft" placeholder="filter by name" value="${esc(text)}"></div><div id="list"></div>`;
  const draw = () => {
    const on = [...document.querySelectorAll(".filters input[type=checkbox]:checked")].map(i => i.value);
    const t = $("#ft").value.toLowerCase();
    sessionStorage.setItem("cm-flags", JSON.stringify(on)); sessionStorage.setItem("cm-text", t);
    const rows = D.Cards.filter(c => on.every(f => c.Flags.includes(f)) && (!t || (c.Class + " " + c.MsgName + " " + hex(c.Number) + " " + c.Summary).toLowerCase().includes(t)));
    $("#list").innerHTML = `<p class="mute">${rows.length} shown</p><table><tr><th>Card</th><th>MSG</th><th>Texts</th><th>Exits</th><th>Ways in</th><th>Flags</th><th>What it is</th></tr>${rows.map(c => {
      const own = c.Loads.filter(l => l.Kind === "loads").map(l => files.get(key(l.File))).filter(Boolean);
      const blocks = own.flatMap(f => f.Blocks); const unshown = blocks.filter(b => b.Status !== "shown").length;
      return `<tr><td>${cardLink(c.Number)}</td><td>${fileLink(c.MsgName)}</td><td>${blocks.length ? `${blocks.length - unshown}/${blocks.length} shown` : ""}</td>
        <td>${c.Exits.length}</td><td>${c.Incoming.length + c.OtherEntries.length}</td><td>${c.Flags.map(f => `<span class="tag">${esc(f)}</span>`).join("")}</td>
        <td class="mute">${esc(c.Summary.slice(0, 160))}</td></tr>`; }).join("")}</table>`;
  };
  document.querySelectorAll(".filters input").forEach(i => i.addEventListener("input", draw));
  draw();
}

function graph(c) {
  const ins = c.Incoming.slice(0, 14), outs = [...new Set(c.Exits.filter(e => e.Target != null && e.Target !== c.Number).map(e => e.Target))].slice(0, 18);
  const W = 760, rowH = 22, H = Math.max(ins.length, outs.length, 1) * rowH + 30, cx = W / 2, cy = H / 2;
  const node = (n, x, y, anchor) => `<a href="#/card/${n}"><text x="${x}" y="${y + 4}" text-anchor="${anchor}">${esc(hex(n) + " " + (cards.get(n)?.Class || ""))}</text></a>`;
  let s = `<svg class="graph" width="${W}" height="${H}">`;
  ins.forEach((n, i) => { const y = 15 + i * rowH + (H - 30 - ins.length * rowH) / 2 + rowH / 2; s += `<line x1="230" y1="${y}" x2="${cx - 70}" y2="${cy}" stroke="#90a4ae"/>` + node(n, 225, y, "end"); });
  outs.forEach((n, i) => {
    const y = 15 + i * rowH + (H - 30 - outs.length * rowH) / 2 + rowH / 2;
    const ok = c.Exits.some(e => e.Target === n && e.Verdict === "possible");
    s += `<line x1="${cx + 70}" y1="${cy}" x2="${W - 230}" y2="${y}" stroke="${ok ? "#66bb6a" : "#e57373"}" ${ok ? "" : "stroke-dasharray='4 3'"}/>` + node(n, W - 225, y, "start");
  });
  s += `<rect x="${cx - 70}" y="${cy - 14}" width="140" height="28" rx="6" fill="#37474f"/><text x="${cx}" y="${cy + 4}" fill="#fff" text-anchor="middle">${esc(hex(c.Number) + " " + c.Class.slice(0, 18))}</text></svg>`;
  return s + `<div class="mute">left: cards that lead here; right: where it goes (red dashes: only behind impossible conditions)</div>`;
}

function cardPage(n) {
  const c = cards.get(n);
  if (!c) { $("#main").innerHTML = `<p>No card ${n}.</p>`; return; }
  const texts = [...c.Texts].sort((a, b) => (a.Block ?? 999) - (b.Block ?? 999));
  const tests = c.Access.filter(a => a.Kind === "test"), reads = c.Access.filter(a => a.Kind === "read"), writes = c.Access.filter(a => a.Kind === "write");
  const accRows = list => list.map(a => `<tr><td>${stateLink(a.Key)}</td><td class="mono">${esc(a.Detail)}</td><td>${a.MenuLine ?? ""}</td><td>${a.TestVerdict ? `<span class="${a.TestVerdict === "never true" ? "v-impossible" : ""}">${esc(a.TestVerdict)}</span> <span class="mute">${esc(a.Why)}</span>` : ""}</td><td>${src(a.At)}</td></tr>`).join("");
  $("#main").innerHTML = `<h2>${hex(c.Number)} ${esc(c.Class)} <span class="mute">${esc(c.MsgName)}</span></h2>
    <p>${esc(c.Summary)}</p><p>${src(c.At)} ${c.Flags.map(f => `<span class="tag">${esc(f)}</span>`).join("")}</p>
    <p><b>Texts:</b> ${esc(c.TextSource)} — ${c.Loads.map(l => `${l.Kind} ${fileLink(l.File)} ${src(l.At)} ${guards(l.Guards)}`).join("; ") || "none"}</p>
    <p><b>Ways in:</b> ${c.Incoming.map(cardLink).join(", ") || "<i>no card</i>"} ${c.OtherEntries.map(e => `<div class="mute">${esc(e)}</div>`).join("")}</p>
    ${graph(c)}
    <h3>Text blocks</h3><table><tr><th>Block</th><th>File</th><th>How</th><th>Line</th><th>Status</th><th>Conditions</th><th>Where</th></tr>
    ${texts.map(t => `<tr><td>${t.Block ?? `<span class="s-maybe">computed</span>`}${t.Block == null ? `<div class="mono mute">${esc(t.Expression)}</div>` : ""}</td>
      <td>${t.File.startsWith("(") ? `<span class="mute">${esc(t.File)}</span>` : fileLink(t.File)}</td><td>${esc(t.Via)}</td><td>${t.MenuLine ?? ""}</td><td>${verdict(t.Verdict)}</td><td>${guards(t.Guards)}</td><td>${src(t.At)}</td></tr>`).join("")}</table>
    <h3>Exits</h3><table><tr><th>To</th><th>Menu line</th><th>Status</th><th>Conditions</th><th>Where</th></tr>
    ${c.Exits.map(e => `<tr><td>${e.Target != null ? cardLink(e.Target) : `<span class="mute">${esc(e.Special)}: </span><span class="mono">${esc(e.Expression)}</span>`}</td><td>${e.MenuLine ?? ""}</td><td>${verdict(e.Verdict)}</td><td>${guards(e.Guards)}</td><td>${src(e.At)}</td></tr>`).join("")}</table>
    <h3>World state</h3>
    <details open><summary>Tests (${tests.length})</summary><table><tr><th>Item</th><th>Condition</th><th>Line</th><th>Can it be true?</th><th>Where</th></tr>${accRows(tests)}</table></details>
    <details><summary>Reads (${reads.length})</summary><table><tr><th>Item</th><th>Read</th><th>Line</th><th></th><th>Where</th></tr>${accRows(reads)}</table></details>
    <details><summary>Writes (${writes.length})</summary><table><tr><th>Item</th><th>Write</th><th>Line</th><th></th><th>Where</th></tr>${accRows(writes)}</table></details>
    <h3>Notes in the script</h3>${c.Notes.map(nt => `<div class="note ${esc(nt.Kind)}"><b>${esc(nt.Kind)}</b> ${esc(nt.Text)} <div class="mono mute">${esc(nt.Annotates)} — ${src(nt.At)}</div></div>`).join("") || "<p class='mute'>none</p>"}`;
}

function filesPage() {
  const only = sessionStorage.getItem("cm-unshown") === "1";
  const rows = D.Files.filter(f => !only || f.Blocks.some(b => b.Status !== "shown"));
  const count = (f, s) => f.Blocks.filter(b => b.Status === s).length;
  const S = ["shown", "impossible", "mode-only", "no-entry", "maybe", "never-named"];
  $("#main").innerHTML = `<h2>Message files (${D.Files.length})</h2><label><input type="checkbox" id="un" ${only ? "checked" : ""}> only files with blocks not shown</label>
    <table><tr><th>File</th><th>Cards</th><th>Blocks</th>${S.map(s => `<th>${status(s)}</th>`).join("")}<th>Twins</th></tr>
    ${rows.map(f => `<tr><td>${fileLink(f.Name)}</td><td>${f.Cards.map(cardLink).join(", ")}</td><td>${f.Blocks.length}</td>${S.map(s => `<td>${count(f, s) || ""}</td>`).join("")}<td>${f.Blocks.some(b => b.MenuTwins.length) ? "yes" : ""}</td></tr>`).join("")}</table>`;
  $("#un").addEventListener("change", e => { sessionStorage.setItem("cm-unshown", e.target.checked ? "1" : "0"); filesPage(); });
}

function filePage(name) {
  const f = files.get(key(name));
  if (!f) { $("#main").innerHTML = `<p>No file ${esc(name)}.</p>`; return; }
  $("#main").innerHTML = `<h2>${esc(f.Name)}</h2><p>Loaded by ${f.Cards.map(cardLink).join(", ") || "<b>no card</b>"}. ${esc(f.Status)}.</p>
    <table><tr><th>#</th><th>Status</th><th>Text</th><th>Shown by</th><th>Menu twins</th></tr>
    ${f.Blocks.map(b => `<tr id="b${b.Index}"><td>${b.Index}</td><td>${status(b.Status)}</td><td><pre class="block">${esc(b.Text)}</pre></td>
      <td>${b.Refs.map(r => `<div class="mono">${esc(r)}</div>`).join("")}</td><td>${b.MenuTwins.map(i => `<a href="#/file/${encodeURIComponent(f.Name)}" onclick="setTimeout(()=>document.getElementById('b${i}').scrollIntoView(),0)">${i}</a>`).join(", ")}</td></tr>`).join("")}</table>`;
}

function statesPage() {
  const cats = [...new Set(D.States.map(s => s.Category))].sort();
  $("#main").innerHTML = `<h2>World state (${D.States.length})</h2>${cats.map(cat => `<h3>${esc(cat)}</h3><table><tr><th>Item</th><th>What</th><th>Writers</th><th>Readers</th><th>Verdict</th></tr>
    ${D.States.filter(s => s.Category === cat).map(s => `<tr><td>${stateLink(s.Key)}</td><td class="mute">${esc(s.Label === s.Key ? "" : s.Label)}</td><td>${s.Writers.filter(w => w.Live).length} live / ${s.Writers.length}</td><td>${s.Readers.length}</td><td>${esc(s.Verdict)}</td></tr>`).join("")}</table>`).join("")}`;
}

function statePage(k) {
  const s = states.get(k);
  if (!s) { $("#main").innerHTML = `<p>No item ${esc(k)}.</p>`; return; }
  const site = w => `<tr><td>${w.Card != null ? cardLink(w.Card) : esc(w.Where)}</td><td>${esc(w.Kind)}</td><td class="mono">${esc(w.Detail)}</td><td>${w.Live ? "" : `<span class="v-impossible">never runs</span>`}${w.Verdict ? `<span class="${w.Verdict === "never true" ? "v-impossible" : ""}">${esc(w.Verdict)}</span>` : ""}</td><td>${src(w.At)}</td></tr>`;
  $("#main").innerHTML = `<h2>${esc(s.Key)}</h2><p>${esc(s.Label)}</p><p><b>${esc(s.Verdict)}</b></p>
    ${s.Bits && s.Bits.length ? `<h3>Who sets each bit</h3><ul>${s.Bits.map(b => `<li class="mono">${esc(b)}</li>`).join("")}</ul>` : ""}
    ${s.Values.length ? `<p>Values it can hold in play: <span class="mono">${s.Values.map(esc).join(", ")}</span></p>` : ""}${s.Data ? `<p class="mute">${esc(s.Data)}</p>` : ""}
    <h3>Writers (${s.Writers.length})</h3><table><tr><th>Who</th><th>Kind</th><th>Code</th><th></th><th>Where</th></tr>${s.Writers.map(site).join("")}</table>
    <h3>Readers and tests (${s.Readers.length})</h3><table><tr><th>Who</th><th>Kind</th><th>Code</th><th>Can it be true?</th><th>Where</th></tr>${s.Readers.map(site).join("")}</table>`;
}

function uncalledPage() {
  $("#main").innerHTML = `<h2>Methods nothing calls (${D.UncalledMethods.length})</h2><p class="mute">Ordinary methods of src/ that no live code reaches (handler values no live code installs count too). Tests and reflection are not counted.</p>
    <input id="uf" placeholder="filter"><table id="ut"></table>`;
  const draw = () => { const t = $("#uf").value.toLowerCase();
    $("#ut").innerHTML = `<tr><th>Method</th><th>Its callers (uncalled too)</th><th>Where</th></tr>` + D.UncalledMethods.filter(m => !t || m.Name.toLowerCase().includes(t)).map(m => `<tr><td class="mono">${esc(m.Name)}</td><td class="mono">${m.Callers.map(esc).join("<br>")}</td><td>${src(m.At)}</td></tr>`).join(""); };
  $("#uf").addEventListener("input", draw); draw();
}

function searchPage(q) {
  q = (q || "").trim(); const t = q.toLowerCase();
  if (!t) return cardsPage();
  const cs = D.Cards.filter(c => (hex(c.Number) + " " + c.Number + " " + c.Class + " " + c.MsgName + " " + c.Summary).toLowerCase().includes(t));
  const bs = []; for (const f of D.Files) for (const b of f.Blocks) if (b.Text.toLowerCase().includes(t)) bs.push([f, b]);
  const ss = D.States.filter(s => (s.Key + " " + s.Label).toLowerCase().includes(t));
  $("#main").innerHTML = `<h2>Search: ${esc(q)}</h2><h3>Cards (${cs.length})</h3>${cs.slice(0, 200).map(c => `<div>${cardLink(c.Number)} <span class="mute">${esc(c.Summary.slice(0, 120))}</span></div>`).join("")}
    <h3>World state (${ss.length})</h3>${ss.map(s => `<div>${stateLink(s.Key)} <span class="mute">${esc(s.Label)}</span></div>`).join("")}
    <h3>Text blocks (${bs.length})</h3><table><tr><th>File</th><th>#</th><th>Status</th><th>Text</th></tr>${bs.slice(0, 300).map(([f, b]) => `<tr><td>${fileLink(f.Name)}</td><td>${b.Index}</td><td>${status(b.Status)}</td><td class="mute">${esc(b.Opening.slice(0, 200))}</td></tr>`).join("")}</table>`;
}

function aboutPage() {
  $("#main").innerHTML = `<h2>About this map</h2>
    <p>Made ${esc(D.Generated)} from commit <span class="mono">${esc(D.Commit)}</span>; game data from <span class="mono">${esc(D.GameFolder)}</span>; ${D.BindingErrors} binding errors in the compilation (host package types; none in the cards).</p>
    ${D.Warnings.map(w => `<p class="v-impossible">${esc(w)}</p>`).join("")}
    <h3>What the statuses mean</h3><ul>
    <li>${status("shown")}: some card shows the block on a path nothing rules out.</li>
    <li>${status("impossible")}: named only behind a condition that can never be true (the state it tests is never written so, or only by code nothing calls), or on a menu line no path enables, or under a DORMANT note on a menu line.</li>
    <li>${status("mode-only")}: named only on a path that needs a Fixed or Restored rule.</li>
    <li>${status("no-entry")}: named only by cards with no traced way in. Some of those are placed by battle maps the game builds from its data files (mines, castles, the fortress): the map does not trace those, so this status is a lead, not a proof.</li>
    <li>${status("maybe")}: not named by a constant, but a card that loads the file computes a block number at run time.</li>
    <li>${status("never-named")}: no card names it.</li></ul>
    <p>Conditions are judged with what the map knows: the values the place flags can hold (from DARKLAND.LOC and every live writer, each under its own conditions), events, facts and quests nothing live writes, buildings no city has, and the Fixed and Restored switches (off in the original). Anything else counts as possible. The play layer (which blocks recorded sessions really show) is not in this map yet.</p>`;
}

$("#q").addEventListener("keydown", e => { if (e.key === "Enter") location.hash = "#/search/" + encodeURIComponent(e.target.value); });
window.addEventListener("hashchange", route);
route();
</script>
</body>
</html>
""";
}
