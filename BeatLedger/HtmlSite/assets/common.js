/* Shared by the tabs: the chart model built from data/charts.js + data/scores.js, the folder tree, the chart list dialog, helpers */
(function () {
  'use strict';
  var C = window.RSM_CHARTS || { sides: [], chartTypes: [], diffLetters: '', clearMarks: [], djLevels: [], series: {}, songs: [], charts: [], groups: [] };
  var S = window.RSM_SCORES || { scores: [], groups: [] };
  /* DOUBLE BATTLE (data/db.js, null when the client doesn't show DB): the bests by category */
  var D = window.RSM_DB || null;
  var RSM = window.RSM = { tabs: {} };

  /* The viewer's settings, per page: localStorage is shared by every page of the host, so one key per page folder
     (rsm:<path without index.html>) holds all of the page's settings as JSON (values are strings, null = removed). A setting not in it
     yet is read from its old key of its own (rsm.xxx), so that the choices made before carry over. Read again before each write:
     another tab of the same page may have saved meanwhile */
  var PAGE_KEY = 'rsm:' + location.pathname.replace(/[^\/]*$/, '');
  function readPage() { try { return JSON.parse(localStorage.getItem(PAGE_KEY) || '{}') || {}; } catch (e) { return {}; } }
  RSM.load = function (name) {
    var p = readPage();
    if (Object.prototype.hasOwnProperty.call(p, name)) { return p[name]; }
    try { return localStorage.getItem(name); } catch (e) { return null; }
  };
  RSM.save = function (name, value) {
    try {
      var p = readPage();
      p[name] = value == null ? null : String(value);
      localStorage.setItem(PAGE_KEY, JSON.stringify(p));
    } catch (e) { /* only for this visit */ }
  };
  RSM.remove = function (name) { RSM.save(name, null); };

  /* The parts the export has (meta.js sides: SP, DP, DB; every part in an export before the choice). A part left out has no scores,
     updates, plays or arcade scores; its buttons and choices are taken away */
  var PARTS = (window.RSM_META || {}).sides || ['SP', 'DP', 'DB'];
  RSM.exported = function (part) { return PARTS.indexOf(part) >= 0; };
  /* SP and DP of the export (the score list's, the statistics' and AC比較's sides before DB) */
  RSM.playSides = ['SP', 'DP'].filter(RSM.exported);

  /* DOUBLE BATTLE shown: the viewer's choice (remembered), shown at first when the export has it; always when it is all the export has */
  var DB_KEY = 'rsm.showDb';
  RSM.hasDb = !!D;
  RSM.showDb = RSM.hasDb;
  try { var dbSaved = RSM.load(DB_KEY); if (RSM.hasDb && RSM.playSides.length && (dbSaved === '0' || dbSaved === '1')) { RSM.showDb = dbSaved === '1'; } } catch (e) { /* no storage */ }
  RSM.dbNames = {};
  if (D) { D.categories.forEach(function (c) { RSM.dbNames[c[0]] = c[1]; }); }
  RSM.isDb = function (side) { return RSM.dbNames.hasOwnProperty(side); };
  /* The play sides of the score list and the statistics: SP, DP (those exported), then the DB categories when shown */
  RSM.sides = function () { return RSM.playSides.concat(RSM.showDb ? D.categories.map(function (c) { return c[0]; }) : []); };
  /* A tab's side when its own is not there (first view, or a side not exported) */
  RSM.firstSide = function () { return RSM.sides()[0] || 'SP'; };
  RSM.sideName = function (side) { return RSM.dbNames[side] || side; };
  /* A DOUBLE BATTLE chart short in a list: DBH(R) for DBH（DBR系）, the category without "DB" and "系" */
  RSM.dbChartShort = function (df, side) { return df + '(' + RSM.sideName(side).replace(/DB|系/g, '') + ')'; };
  /* The side buttons (data-v = side) */
  RSM.sideButtons = function (el) {
    el.innerHTML = RSM.sides().map(function (s) { return '<button type="button" data-v="' + s + '">' + RSM.wn(RSM.sideName(s), RSM.sideName(s).replace(/系$/, '')) + '</button>'; }).join('');
  };

  RSM.$ = function (id) { return document.getElementById(id); };
  RSM.esc = function (s) {
    return String(s == null ? '' : s).replace(/[&<>"']/g, function (c) {
      return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
    });
  };
  /* A text for wide screens and a shorter one for phones (the same when they don't differ); both escaped */
  RSM.wn = function (wide, narrow) {
    return wide === narrow ? RSM.esc(wide) : '<span class="wide-only">' + RSM.esc(wide) + '</span><span class="narrow-only">' + RSM.esc(narrow) + '</span>';
  };
  /* Short clear marks for phones (FC, EXH ...) */
  var SHORT_MARKS = { 'NO PLAY': 'NP', 'FAILED': 'FAIL', 'ASSIST CLEAR': 'AC', 'EASY CLEAR': 'EC', 'CLEAR': 'CL', 'HARD CLEAR': 'HC',
    'EXHARD CLEAR': 'EXH', 'FULLCOMBO CLEAR': 'FC', 'PERFECT CLEAR': 'PFC', 'LOCKED': '未解禁', 'NOT DISPLAYED': '非表示' };
  RSM.shortMark = function (mark) { return SHORT_MARKS[mark] || mark; };
  RSM.n0 = function (n) { return n.toLocaleString('ja-JP'); };
  RSM.f2 = function (v) { return v.toLocaleString('ja-JP', { minimumFractionDigits: 2, maximumFractionDigits: 2 }); };
  RSM.chartTypes = C.chartTypes;
  RSM.clearMarks = C.clearMarks;
  RSM.djLevels = C.djLevels;
  RSM.seriesName = function (no) { return C.series[no] || 'Ver.' + no; };

  /* Clear mark → lamp color class */
  var MARK_LAMP = { 'FAILED': 'F', 'ASSIST CLEAR': 'AC', 'EASY CLEAR': 'EC', 'CLEAR': 'NC', 'HARD CLEAR': 'HC', 'EXHARD CLEAR': 'EX', 'FULLCOMBO CLEAR': 'FC', 'PERFECT CLEAR': 'PFC' };
  /* The text color of a clear mark (as the client's ChartColors.Lamp; the updates tab paints the cells instead) */
  RSM.markClass = function (mark) { return MARK_LAMP[mark] ? 'lc-' + MARK_LAMP[mark] : ''; };
  /* The text color of a chart type (B N H A L, the first letter of the type or the last of SPA / DBA), as the client's ChartColors */
  RSM.chartClass = function (letter) { return letter && 'BNHAL'.indexOf(letter) >= 0 ? 'ct-' + letter : ''; };
  RSM.played = function (r) { return r.cm !== 'NO PLAY' && r.cm !== 'LOCKED' && r.cm !== 'NOT DISPLAYED'; };
  RSM.unlocked = function (r) { return r.cm !== 'LOCKED' && r.cm !== 'NOT DISPLAYED'; };

  /* The breakdown bars by clear lamp / DJ LEVEL (曲スコア一覧's breakdown, 統計's 帯グラフ): name, short text, fill, the best first.
     PERFECT counts as FC (the game keeps no PERFECT and lights the folder FC). The same colors as the client (LampBars.cs) */
  RSM.BD_LAMPS = [
    ['FULLCOMBO CLEAR', 'FC', '#009ba5'], ['EXHARD CLEAR', 'EXH', '#ebb900'],
    ['HARD CLEAR', 'HARD', '#d72d2d'], ['CLEAR', 'CLEAR', '#1e6ee6'], ['EASY CLEAR', 'EASY', '#41a532'],
    ['ASSIST CLEAR', 'ASSIST', '#9155d7'], ['FAILED', 'FAILED', '#6e737d']];
  RSM.BD_DJ = [
    /* MAX counts in AAA (as PERFECT in FC): its tooltip splits it into MAX, MAX- and AAA+ */
    ['AAA以上', 'AAA以上', '#d7a000', 'AAA'], ['AA', 'AA', '#919baf'], ['A', 'A', '#288c50'], ['B', 'B', '#4678be'],
    ['C', 'C', '#6e96cd'], ['D', 'D', '#91acd7'], ['E', 'E', '#afc1e1'], ['F', 'F', '#c8d2e8']];
  /* A chart's key in a bar: the clear mark (PERFECT as FC) or the DJ LEVEL */
  RSM.bdLampKey = function (r) { return r.cm === 'PERFECT CLEAR' ? 'FULLCOMBO CLEAR' : r.cm; };
  RSM.bdDjKey = function (r) { return r.dl === 'MAX' || r.dl === 'AAA' ? 'AAA以上' : r.dl; };
  /* The shares right of 統計's bars: [name, test, the name alone (PLAYED, MAX; else "EASY 以上"), not shown until 右の割合 is changed]
     (PLAYED, ASSIST .. EXHARD, FC or better; PLAYED, A .. MAX- or better, MAX), as LampBars.LampShares / DjShares */
  function marksIn(list) { return function (r) { return list.indexOf(r.cm) >= 0; }; }
  function levelsIn(list) { return function (r) { return list.indexOf(r.dl) >= 0; }; }
  RSM.BD_LAMP_SHARES = [
    ['PLAYED', marksIn(['FAILED', 'ASSIST CLEAR', 'EASY CLEAR', 'CLEAR', 'HARD CLEAR', 'EXHARD CLEAR', 'FULLCOMBO CLEAR', 'PERFECT CLEAR']), true, true],
    ['ASSIST', marksIn(['ASSIST CLEAR', 'EASY CLEAR', 'CLEAR', 'HARD CLEAR', 'EXHARD CLEAR', 'FULLCOMBO CLEAR', 'PERFECT CLEAR'])],
    ['EASY', marksIn(['EASY CLEAR', 'CLEAR', 'HARD CLEAR', 'EXHARD CLEAR', 'FULLCOMBO CLEAR', 'PERFECT CLEAR'])],
    ['CLEAR', marksIn(['CLEAR', 'HARD CLEAR', 'EXHARD CLEAR', 'FULLCOMBO CLEAR', 'PERFECT CLEAR'])],
    ['HARD', marksIn(['HARD CLEAR', 'EXHARD CLEAR', 'FULLCOMBO CLEAR', 'PERFECT CLEAR'])],
    ['EXH', marksIn(['EXHARD CLEAR', 'FULLCOMBO CLEAR', 'PERFECT CLEAR'])],
    ['FC', marksIn(['FULLCOMBO CLEAR', 'PERFECT CLEAR']), false, true]];
  RSM.BD_DJ_SHARES = [
    ['PLAYED', function (r) { return r.ex > 0; }, true, true],
    ['B', levelsIn(['B', 'A', 'AA', 'AAA', 'MAX'])], ['A', levelsIn(['A', 'AA', 'AAA', 'MAX'])], ['AA', levelsIn(['AA', 'AAA', 'MAX'])], ['AAA', levelsIn(['AAA', 'MAX'])],
    ['MAX-', function (r) { return r.dl === 'MAX' || RSM.maxMinus(r); }], ['MAX', levelsIn(['MAX']), true, true]];
  /* A share's column heading ("EASY以上", "PLAYED") and its text in a menu or tooltip ("EASY 以上") */
  RSM.shareHead = function (x) { return x[2] ? x[0] : x[0] + '以上'; };
  RSM.shareText = function (x) { return x[2] ? x[0] : x[0] + ' 以上'; };
  /* What some charts hold that their part's name doesn't tell: PERFECT 3 of FC charts, MAX 1・MAX- 12・AAA+ 40 of AAA charts (MAX- not
     MAX, AAA+ below MAX-); null when nothing (as LampBars.Detail) */
  RSM.bdDetail = function (rows, bar) {
    if (bar === 'DJ LEVEL') {
      var aaa = rows.filter(function (r) { return r.dl === 'AAA' || r.dl === 'MAX'; });
      if (!aaa.length) { return null; }
      var max = aaa.filter(function (r) { return r.dl === 'MAX'; }).length, minus = aaa.filter(RSM.maxMinus).length;
      return (max ? 'MAX ' + RSM.n0(max) + '・' : '') + 'MAX- ' + RSM.n0(minus) + '・AAA+ ' + RSM.n0(aaa.length - max - minus);
    }
    var perfect = rows.filter(function (r) { return r.cm === 'PERFECT CLEAR'; }).length;
    return perfect ? 'PERFECT ' + RSM.n0(perfect) : null;
  };
  /* Dark text on a light fill */
  RSM.bdLight = function (hex) {
    var n = parseInt(hex.slice(1), 16);
    return ((n >> 16) * 0.299 + ((n >> 8) & 255) * 0.587 + (n & 255) * 0.114) > 160;
  };
  /* Whole percents from 10 %, one decimal below; never 100 % unless it is all of them */
  RSM.bdPct = function (n, total) {
    if (!total) { return '-'; }
    var p = n * 100 / total;
    /* 99.7%: from 99 % one decimal, never 100 % unless it is all of them */
    if (p >= 99 && n < total) { return (Math.floor(p * 10) / 10).toFixed(1) + '%'; }
    if (p >= 10) { return (n < total ? Math.min(Math.round(p), 99) : 100) + '%'; }
    return (n ? Math.max(Math.round(p * 10) / 10, 0.1) : 0) + '%';
  };
  /* The segments of one bar ('クリアランプ' or 'DJ LEVEL') of the counted charts, the best on the left: a tooltip with the count and
     the share of it or better; registry gets { title, rows } for each segment (data-i is its index, for the click's chart list).
     LOCKED / NOT DISPLAYED among the charts are 未解禁 at the right */
  RSM.bdSegments = function (bar, charts, title, registry) {
    var parts = bar === 'DJ LEVEL' ? RSM.BD_DJ : RSM.BD_LAMPS, key = bar === 'DJ LEVEL' ? RSM.bdDjKey : RSM.bdLampKey;
    var total = charts.length, atLeast = 0, html = '';
    var groups = parts.map(function () { return []; }), np = [], lk = [];
    charts.forEach(function (r) {
      if (!RSM.unlocked(r)) { lk.push(r); return; }
      var v = key(r), i = -1;
      parts.forEach(function (p, j) { if (p[0] === v) { i = j; } });
      (i >= 0 ? groups[i] : np).push(r);
    });
    function seg(name, short, rows, cls, fill, ranked, first, shorter) {
      if (!rows.length) { return; }
      atLeast += ranked ? rows.length : 0;
      /* The FC segment is "FC/PFC" when it has a PERFECT, for those who care */
      var perfect = name === 'FULLCOMBO CLEAR' ? rows.filter(function (r) { return r.cm === 'PERFECT CLEAR'; }).length : 0;
      if (perfect) { name = 'FULLCOMBO / PERFECT CLEAR'; short = 'FC/PFC'; shorter = 'FC'; }
      var detail = RSM.bdDetail(rows, bar);
      var tip = bar + ': ' + name + '  ' + RSM.n0(rows.length) + ' 譜面（' + RSM.bdPct(rows.length, total) + '）'
        + (perfect ? '\nうち PERFECT CLEAR: ' + RSM.n0(perfect) + ' 譜面' : '')
        + (bar === 'DJ LEVEL' && detail ? '\nうち ' + detail : '')
        + (ranked && !first ? '\n' + name + ' 以上: ' + RSM.n0(atLeast) + ' 譜面（' + RSM.bdPct(atLeast, total) + '）' : '') + '\nクリックで譜面の一覧';
      registry.push({ title: title + ' / ' + bar + ': ' + name + (detail ? '（' + detail + '）' : ''), rows: rows });
      html += '<div class="bd-seg' + cls + '" data-i="' + (registry.length - 1) + '" title="' + RSM.esc(tip) + '" style="flex:' + rows.length + ' 1 0'
        + (fill ? ';background:' + fill : '') + '"><span' + (shorter ? ' data-s="' + shorter + ' "' : '') + '>' + short + ' </span>' + RSM.bdPct(rows.length, total) + '</div>';
    }
    var first = true;
    parts.forEach(function (p, i) {
      if (groups[i].length) { seg(p[0], p[1], groups[i], RSM.bdLight(p[2]) ? ' light' : '', p[2], true, first, p[3]); first = false; }
    });
    seg('NO PLAY', 'NO PLAY', np, ' np light', null, false);
    seg('未解禁', '未解禁', lk, ' lk light', null, false);
    return html;
  };
  /* Hides a segment's name, then its percent, when they don't fit (segments: .bd-seg with the name in a first <span>) */
  RSM.bdFit = function (segs) {
    Array.prototype.forEach.call(segs, function (s) {
      var name = s.firstChild;
      if (name.dataset.l == null) { name.dataset.l = name.textContent; }
      name.textContent = name.dataset.l;
      name.style.display = '';
      s.style.color = '';
      if (s.scrollWidth > s.clientWidth && name.dataset.s) { name.textContent = name.dataset.s; }
      if (s.scrollWidth > s.clientWidth) { name.style.display = 'none'; }
      if (s.scrollWidth > s.clientWidth) { s.style.color = 'transparent'; }
    });
  };

  /* DJ POINT × 10000 from the EX score, the clear mark and the DJ LEVEL (HtmlExport.PageDjPoint) */
  var LAMP_BONUS = { 'EASY CLEAR': 5, 'CLEAR': 10, 'HARD CLEAR': 20, 'EXHARD CLEAR': 25, 'FULLCOMBO CLEAR': 30, 'PERFECT CLEAR': 30 };
  var GRADE_BONUS = { 'A': 10, 'AA': 15, 'AAA': 20, 'MAX': 20 };
  function djPoint(ex, cm, dl) { return ex > 0 ? ex * (100 + (LAMP_BONUS[cm] || 0) + (GRADE_BONUS[dl] || 0)) : null; }

  /* Charts: index = position in charts.js and scores.js.
     charts.js songs: [id, title, artist, genre, series, BPM max, [side × 5 + chart type, level, notes, ...], BPM text]
     scores.js: [clear mark, DJ LEVEL, EX, miss, clear rate × 100, clear count, play count, PG, GR, BAD, POOR, DJ POINT × 10000 override] */
  function at(a, i) { return a && a[i] !== undefined ? a[i] : null; }
  var nTypes = C.chartTypes.length;
  RSM.charts = [];
  C.songs.forEach(function (s) {
    var song = {
      songId: s[0], title: s[1], artist: at(s, 2) || '', genre: at(s, 3) || '', seriesNo: s[4],
      seriesName: C.series[s[4]] || ('Ver.' + s[4]), bpmMax: at(s, 5) || 0, bpm: at(s, 7) != null ? s[7] : (s[5] ? String(s[5]) : '')
    };
    var list = s[6] || [];
    for (var k = 0; k + 2 < list.length; k += 3) {
      var i = RSM.charts.length, sc = S.scores[i] || [];
      var side = C.sides[Math.floor(list[k] / nTypes)], typeIdx = list[k] % nTypes;
      var cm = C.clearMarks[at(sc, 0)] || 'NO PLAY', dl = C.djLevels[at(sc, 1)] || 'NO PLAY', ex = at(sc, 2);
      var djp = at(sc, 11) != null ? (sc[11] < 0 ? null : sc[11]) : djPoint(ex, cm, dl), rate = at(sc, 4);
      var r = Object.create(song);
      r.i = i; r.side = side; r.typeIdx = typeIdx; r.type = C.chartTypes[typeIdx]; r.diff = side + C.diffLetters.charAt(typeIdx);
      r.level = list[k + 1]; r.notes = list[k + 2] || 0;
      r.cm = cm; r.dl = dl; r.ex = ex; r.miss = at(sc, 3); r.rate = rate == null ? null : rate / 100; r.cc = at(sc, 5); r.pc = at(sc, 6);
      r.pg = at(sc, 7); r.gr = at(sc, 8); r.bad = at(sc, 9); r.poor = at(sc, 10);
      r.djp = djp == null ? null : djp / 10000; r.sdjp = null; r.best = false;
      RSM.charts.push(r);
    }
  });
  /* DOUBLE BATTLE charts: every SP chart once per category (notes × 2, shown as DBA ...). No DJ POINT or clear rate.
     db.js scores: { code: [[SP chart index, clear mark, DJ LEVEL, EX, miss, clear count, play count, PG, GR, BAD, POOR]] } */
  var dbOf = {};
  if (D) {
    var spCharts = RSM.charts.filter(function (r) { return r.side === 'SP'; });
    D.categories.forEach(function (c) {
      var code = c[0], best = {};
      (D.scores[code] || []).forEach(function (a) { best[a[0]] = a; });
      var map = dbOf[code] = {};
      spCharts.forEach(function (sp) {
        var sc = best[sp.i] || [], r = Object.create(Object.getPrototypeOf(sp));
        var hidden = !RSM.unlocked(sp);
        r.i = RSM.charts.length; r.side = code; r.sp = sp.i; r.typeIdx = sp.typeIdx; r.type = sp.type; r.diff = 'DB' + C.diffLetters.charAt(sp.typeIdx);
        r.level = sp.level; r.notes = sp.notes * 2;
        r.cm = hidden ? sp.cm : C.clearMarks[at(sc, 1)] || 'NO PLAY';
        r.dl = hidden ? sp.dl : C.djLevels[at(sc, 2)] || 'NO PLAY';
        r.ex = at(sc, 3); r.miss = at(sc, 4); r.rate = null; r.cc = at(sc, 5); r.pc = at(sc, 6);
        r.pg = at(sc, 7); r.gr = at(sc, 8); r.bad = at(sc, 9); r.poor = at(sc, 10);
        r.djp = null; r.sdjp = null; r.best = false;
        map[sp.i] = r;
        RSM.charts.push(r);
      });
    });
  }

  /* The song's DJ POINT (per play side) and the chart it comes from: highest DJ POINT, then the difficulty (as v_chart) */
  var bySong = {};
  RSM.charts.forEach(function (r) {
    if (r.djp == null) { return; }
    var k = r.songId + r.side;
    var b = bySong[k];
    if (!b || r.djp > b.djp || (r.djp === b.djp && r.diff < b.diff)) { bySong[k] = r; }
  });
  RSM.charts.forEach(function (r) {
    var b = bySong[r.songId + r.side];
    if (b) { r.sdjp = b.djp; r.best = b === r; }
  });

  /* Folder groups (charts.js: those that don't depend on the scores, scores.js: the others) in the client's order */
  /* A folder: [id, name, gaps] (positive n: n after the previous index, from -1; negative -k: k more right after it),
     + gaps of the SP charts DOUBLE BATTLE uses instead (MY FAVORITE: DB uses the DP favorites),
     or [id, name, "cm" / "dl", clear mark / DJ LEVEL index] */
  function fromGaps(gaps) {
    var list = [], prev = -1;
    gaps.forEach(function (t) {
      if (t > 0) { prev += t; list.push(prev); } else { for (var k = 0; k < -t; k++) { list.push(++prev); } }
    });
    return list;
  }
  function folderCharts(f) {
    if (typeof f[2] === 'string') {
      var field = f[2], value = (field === 'cm' ? C.clearMarks : C.djLevels)[f[3]];
      return RSM.charts.filter(function (r) { return r[field] === value; }).map(function (r) { return r.i; });
    }
    return fromGaps(f[2]);
  }
  RSM.groups = C.groups.concat(S.groups).sort(function (a, b) { return a.order - b.order; }).map(function (g) {
    return { id: g.id, name: g.name, folders: g.folders.map(function (f) {
      return { id: f[0], name: f[1], charts: folderCharts(f), dbCharts: Array.isArray(f[3]) ? fromGaps(f[3]) : null };
    }) };
  });
  /* Difficulty tables of other sites (data/tables.js): their columns right of Lv (tableCols), their folder groups (one side each)
     after the others under the tree's 外部難易度表 heading, and the credits (the header's 難易度表について) */
  RSM.tables = (window.RSM_TABLES || []).map(function (x) {
    var t = x.table, cells = {};
    (x.values || []).forEach(function (v) { cells[v[0]] = v.slice(1); });
    return { key: t.key, name: t.name, target: t.target || '', url: t.url || '', desc: t.desc || '', imported: t.imported || '',
      levels: t.levels || [], cols: t.cols || [], cells: cells, groups: x.groups || [] };
  });
  RSM.tables.forEach(function (t) {
    t.groups.forEach(function (g) {
      RSM.groups.push({ id: g.id, name: g.name, side: g.side, table: true, folders: g.folders.map(function (f) {
        return { id: f[0], name: f[1], charts: fromGaps(f[2]), dbCharts: null };
      }) });
    });
  });
  /* A table's columns for the charts listed: when every chart is of a level the table rates and some has a value (as the client) */
  function cellText(c) { return c == null ? '' : Array.isArray(c) ? c[0] : String(c); }
  function cellKey(c) {
    if (c == null) { return -1; }
    if (Array.isArray(c)) { return c[1]; }
    var n = Number(c);
    return isNaN(n) ? 1e9 : n; /* inf, - (not computed): after the numbers */
  }
  RSM.tableCols = function (rows) {
    var cols = [];
    RSM.tables.forEach(function (t) {
      if (!rows.length || !rows.every(function (r) { return t.levels.indexOf(r.level) >= 0; })
        || !rows.some(function (r) { return t.cells[r.i]; })) { return; }
      t.cols.forEach(function (c, j) {
        function cell(r) { var v = t.cells[r.i]; return v ? v[j] : null; }
        cols.push({ id: c.h, h: RSM.esc(c.h), cls: c.r ? 'r' : '', key: function (r) { return cellKey(cell(r)); },
          html: function (r) { return RSM.esc(cellText(cell(r))); } });
      });
    });
    return cols;
  };

  RSM.sideCharts = function (side) { return RSM.charts.filter(function (r) { return r.side === side; }); };
  RSM.folderCharts = function (folder, side) {
    /* DOUBLE BATTLE: the folders hold the SP charts (the clear mark / DJ LEVEL folders the DB charts themselves) */
    var db = dbOf[side];
    return (db && folder.dbCharts ? folder.dbCharts : folder.charts).map(function (i) { var r = RSM.charts[i]; return db && r && r.side === 'SP' ? db[i] : r; })
      .filter(function (r) { return r && r.side === side; });
  };
  /* Folder key: g<group id> (every chart of the side) or f<folder id> */
  RSM.findFolder = function (key) {
    for (var i = 0; i < RSM.groups.length; i++) {
      var g = RSM.groups[i];
      if (key === 'g' + g.id) { return { group: g, folder: null }; }
      for (var j = 0; j < g.folders.length; j++) { if (key === 'f' + g.folders[j].id) { return { group: g, folder: g.folders[j] }; } }
    }
    return null;
  };
  RSM.chartsOf = function (key, side) {
    var f = RSM.findFolder(key);
    return !f ? [] : f.folder ? RSM.folderCharts(f.folder, side) : RSM.sideCharts(side);
  };
  RSM.folderLabel = function (key) {
    var f = RSM.findFolder(key);
    return !f ? '' : f.folder ? f.group.name + ' / ' + f.folder.name : f.group.name + '（全譜面）';
  };

  /* Default order of the charts: title, then the chart type */
  RSM.byTitle = function (a, b) {
    var x = a.title.toLowerCase(), y = b.title.toLowerCase();
    return x < y ? -1 : x > y ? 1 : a.typeIdx - b.typeIdx;
  };

  /* Folder tree: groups (click = every chart of the side) with their folders and counts. state = { sel, open };
     count(folder): the number shown (default: the folder's charts of the side).
     opts (曲スコア一覧): top = { key, label } a node above the groups, lamp(folder or null for top) = html put before the name */
  RSM.folderTree = function (el, side, state, onPick, count, opts) {
    var h = '<ul>';
    /* The difficulty tables' groups are of one side; with some, the headings INFINITAS (top) and 外部難易度表 (as the client) */
    var groups = RSM.groups.filter(function (g) { return !g.side || g.side === side; });
    var sections = groups.some(function (g) { return g.table; }), tablesStarted = false;
    function heading(text) { return '<li class="sec" aria-hidden="true">── ' + text + ' ──</li>'; }
    if (sections) { h += heading('INFINITAS'); }
    if (opts && opts.top) {
      h += '<li><div class="node"><span class="tw leaf"></span><button type="button" class="pick' + (state.sel === opts.top.key ? ' sel' : '')
        + '" data-k="' + opts.top.key + '">' + (opts.lamp ? opts.lamp(null) : '') + RSM.esc(opts.top.label) + '</button></div></li>';
    }
    groups.forEach(function (g) {
      if (sections && g.table && !tablesStarted) { h += heading('外部難易度表'); tablesStarted = true; }
      var key = 'g' + g.id, open = !!state.open[g.id];
      h += '<li><div class="node"><button type="button" class="tw" data-g="' + g.id + '">' + (open ? '▼' : '▶') + '</button>'
        + '<button type="button" class="pick' + (state.sel === key ? ' sel' : '') + '" data-k="' + key + '">' + RSM.esc(g.name) + '</button></div>';
      if (open) {
        h += '<ul>';
        g.folders.forEach(function (f) {
          var fk = 'f' + f.id;
          h += '<li><div class="node"><span class="tw leaf"></span><button type="button" class="pick' + (state.sel === fk ? ' sel' : '')
            + '" data-k="' + fk + '">' + (opts && opts.lamp ? opts.lamp(f) : '') + RSM.wn(f.name, RSM.shortMark(f.name)) + '（' + (count ? count(f) : RSM.folderCharts(f, side).length) + '）</button></div></li>';
        });
        h += '</ul>';
      }
      h += '</li>';
    });
    el.innerHTML = h + '</ul>';
    el.onclick = function (e) {
      var t = e.target.closest('button');
      if (!t) { return; }
      if (t.dataset.g) {
        state.open[t.dataset.g] = !state.open[t.dataset.g];
        RSM.folderTree(el, side, state, onPick, count, opts);
      } else if (t.dataset.k) {
        onPick(t.dataset.k);
      }
    };
  };

  /* Segmented buttons: el's buttons with data-v */
  RSM.seg = function (el, value, onChange) {
    Array.prototype.forEach.call(el.querySelectorAll('button'), function (b) { b.classList.toggle('sel', b.dataset.v === value); });
    el.onclick = function (e) {
      var b = e.target.closest('button');
      if (b && b.dataset.v !== value) { onChange(b.dataset.v); }
    };
  };

  /* Sortable table: cols = [{ id, h, cls, key(r), html(r), td(r) }], state = { sort, desc } (sort: index into cols) or { sortId, desc }
     (the id of the column: the sort stays on its column when the columns change); rows already filtered */
  RSM.table = function (table, cols, rows, state, onSort, rowClass) {
    var dir = state.desc ? -1 : 1;
    if (state.sortId !== undefined) { state.sort = state.sortId == null ? -1 : RSM.colIndex(cols, state.sortId); }
    if (state.sort >= 0) {
      var key = cols[state.sort].key;
      rows = rows.slice().sort(function (a, b) {
        var x = key(a), y = key(b);
        var c = x < y ? -1 : x > y ? 1 : 0;
        return c !== 0 ? c * dir : RSM.byTitle(a, b) * dir;
      });
    }
    table.tHead.innerHTML = '<tr>' + cols.map(function (c, i) {
      var arrow = state.sort === i ? ' <span class="arrow">' + (state.desc ? '▼' : '▲') + '</span>' : '';
      return '<th data-c="' + i + '"' + (c.cls === 'r' || c.cls === 'c' ? ' class="' + c.cls + '"' : '') + (table.dataset.cols && !c.fixed ? ' draggable="true"' : '')
        + '>' + c.h + arrow + '</th>';
    }).join('') + '</tr>';
    table.colsShown = cols;
    table.tBodies[0].innerHTML = rows.map(function (r) {
      var rc = rowClass ? rowClass(r) : '';
      return '<tr' + (rc ? ' class="' + rc + '"' : '') + (typeof r.i === 'number' ? ' data-ci="' + r.i + '"' : '') + '>' + cols.map(function (c) {
        var cls = [c.cls || '', c.td ? c.td(r) : ''].join(' ').trim();
        return '<td' + (cls ? ' class="' + cls + '"' : '') + '>' + c.html(r) + '</td>';
      }).join('') + '</tr>';
    }).join('');
    table.tHead.onclick = function (e) {
      var th = e.target.closest('th');
      if (!th) { return; }
      var c = Number(th.dataset.c);
      state.desc = state.sort === c ? !state.desc : false;
      state.sort = c;
      if (state.sortId !== undefined) { state.sortId = RSM.colId(cols[c]); }
      onSort();
    };
  };
  RSM.colId = function (c) { return c.id || c.h; };
  RSM.colIndex = function (cols, id) {
    for (var i = 0; i < cols.length; i++) { if (RSM.colId(cols[i]) === id) { return i; } }
    return -1;
  };

  /* DJ LEVEL borders (DjLevelBorder in the client): level k (2 E .. 8 AAA) from EX × 9 ≥ max × k, F from 0, MAX = max */
  var LEVEL_NAMES = ['F', '', 'E', 'D', 'C', 'B', 'A', 'AA', 'AAA', 'MAX'];
  function border(notes, k) { return k === 0 ? 0 : k === 9 ? notes * 2 : Math.floor((notes * 2 * k + 8) / 9); }
  /* AAA past the half way to MAX ("MAX-") */
  RSM.maxMinus = function (r) { return r.dl === 'AAA' && r.ex != null && r.notes > 0 && r.ex * 18 >= r.notes * 2 * 17; };
  /* Like the game: the nearer DJ LEVEL with the EX score above it ("AA+100") or short of it ("AAA-50"), "-" at MAX */
  RSM.djPlusMinus = function (r) {
    if (!RSM.played(r) || r.ex == null || r.notes <= 0) { return ''; }
    var max = r.notes * 2, ex = r.ex;
    if (ex >= max) { return '-'; }
    var k = 8;
    while (k >= 2 && ex * 9 < max * k) { k--; }
    var low = k >= 2 ? k : 0, high = k >= 2 ? k + 1 : 2;
    return ex * 18 >= max * (low + high) ? LEVEL_NAMES[high] + '-' + (border(r.notes, high) - ex) : LEVEL_NAMES[low] + '+' + (ex - border(r.notes, low));
  };
  /* Sort key: the EX score short of the next DJ LEVEL, MAX and not played last */
  function nextGap(r) {
    if (!RSM.played(r) || r.ex == null || r.notes <= 0) { return 1e9; }
    var max = r.notes * 2;
    for (var k = 2; k <= 8; k++) { if (r.ex * 9 < max * k) { return border(r.notes, k) - r.ex; } }
    return r.ex >= max ? 1e9 - 1 : max - r.ex;
  }

  /* Columns of a chart (the score list and the chart list dialog) */
  function dash(r, v) { return RSM.played(r) ? (v == null ? '-' : v) : ''; }
  function djp(v, best) { return v == null ? '' : v.toFixed(2) + (best ? '*' : ''); }
  RSM.col = {
    title: { h: '曲名', cls: 'title', key: function (r) { return r.title.toLowerCase(); }, html: function (r) { return '<span title="' + RSM.esc(r.title) + '">' + RSM.esc(r.title) + '</span>'; } },
    artist: { h: 'アーティスト', cls: 'artist', key: function (r) { return r.artist.toLowerCase(); }, html: function (r) { return RSM.esc(r.artist); } },
    bpm: { h: 'BPM', cls: 'r', key: function (r) { return r.bpmMax; }, html: function (r) { return RSM.esc(r.bpm); } },
    series: { h: '登場作品', key: function (r) { return r.seriesNo; }, html: function (r) { return RSM.esc(r.seriesName); } },
    type: { h: RSM.wn('譜面', '譜'), key: function (r) { return r.typeIdx; }, html: function (r) { return RSM.wn(r.type, r.type.charAt(0)); } },
    level: { h: 'Lv', cls: 'r', key: function (r) { return r.level; }, html: function (r) { return r.level; } },
    rate: { h: 'クリアレート', cls: 'r', key: function (r) { return r.rate == null ? -1 : r.rate; }, html: function (r) { return r.rate == null ? '' : r.rate.toFixed(2) + '%'; } },
    mark: { h: RSM.wn('クリアマーク', 'クリア'), key: function (r) { return RSM.clearMarks.indexOf(r.cm); }, html: function (r) { return RSM.wn(r.cm, RSM.shortMark(r.cm)); }, td: function (r) { return RSM.markClass(r.cm); } },
    djLevel: { h: RSM.wn('DJ LV', 'DJ'), key: function (r) { return RSM.djLevels.indexOf(r.dl); }, html: function (r) { return RSM.djHtml(r.dl); }, td: function (r) { return RSM.maxMinus(r) ? 'maxm' : ''; } },
    djpm: { h: RSM.wn('DJ LEVEL±', 'DJ±'), key: nextGap, html: RSM.djPlusMinus },
    ex: { h: 'EXSc', cls: 'r', key: function (r) { return r.ex == null ? -1 : r.ex; }, html: function (r) { return RSM.played(r) && r.ex != null ? r.ex : ''; } },
    count: { h: 'クリア/<br>プレー', cls: 'r', key: function (r) { return r.pc == null ? -1 : r.pc; }, html: function (r) { return r.pc > 0 ? r.cc + '/' + r.pc : ''; } },
    pg: { h: 'PG', cls: 'r', key: function (r) { return r.pg == null ? -1 : r.pg; }, html: function (r) { return dash(r, r.pg); } },
    gr: { h: 'GR', cls: 'r', key: function (r) { return r.gr == null ? -1 : r.gr; }, html: function (r) { return dash(r, r.gr); } },
    miss: { h: 'ミス', cls: 'r', key: function (r) { return r.miss == null ? 1e9 : r.miss; }, html: function (r) { return dash(r, r.miss); } },
    bad: { h: 'BAD', cls: 'r', key: function (r) { return r.bad == null ? -1 : r.bad; }, html: function (r) { return dash(r, r.bad); } },
    poor: { h: 'POOR', cls: 'r', key: function (r) { return r.poor == null ? -1 : r.poor; }, html: function (r) { return dash(r, r.poor); } },
    djp: { h: 'DJ POINT', cls: 'r', key: function (r) { return r.djp == null ? -1 : r.djp; }, html: function (r) { return djp(r.djp, r.best); } },
    sdjp: { h: '曲DJP', cls: 'r', key: function (r) { return r.sdjp == null ? -1 : r.sdjp; }, html: function (r) { return djp(r.sdjp, false); } }
  };
  /* Ids of the columns: the client's column headers (表示設定 has the same ids as the client's) */
  var COL_IDS = { title: '曲名', artist: 'アーティスト', bpm: 'BPM', series: '登場作品', type: '譜面', level: 'Lv', rate: 'クリアレート',
    mark: 'クリアマーク', djLevel: 'DJ LV', djpm: 'DJ LEVEL±', ex: 'EXスコア', count: 'クリア/プレー', pg: 'PG', gr: 'GR', miss: 'ミスカウント',
    bad: 'BAD', poor: 'POOR', djp: 'DJ POINT', sdjp: '曲DJP' };
  Object.keys(COL_IDS).forEach(function (k) { RSM.col[k].id = COL_IDS[k]; });
  RSM.col.type.html = function (r) { return RSM.typeText(r.type, 'scores'); };
  /* The chart and Lv columns in the chart's color, the title of a LEGGENDARIA too (as the client) */
  RSM.col.type.td = function (r) { return RSM.chartClass(r.type.charAt(0)); };
  RSM.col.level.td = RSM.col.type.td;
  RSM.col.title.td = function (r) { return r.type.charAt(0) === 'L' ? 'ct-L' : ''; };
  RSM.col.mark.html = function (r) { return RSM.markHtml(r.cm); };
  /* LOCKED / NOT DISPLAYED in gray; NOT DISPLAYED (can't be played) on a gray ground too */
  RSM.dimRow = function (r) { return RSM.unlocked(r) ? '' : r.cm === 'NOT DISPLAYED' ? 'dim nd-row' : 'dim'; };

  /* 譜面を1文字で (per tab; a phone always has 1 letter): the chart type as text */
  var SHORT_TYPE_DEFAULT = { scores: false, ac: true };
  RSM.shortType = function (tab) {
    var v = RSM.load('shortType.' + tab);
    return v === '1' || (v !== '0' && !!SHORT_TYPE_DEFAULT[tab]);
  };
  RSM.typeText = function (type, tab) { return RSM.shortType(tab) ? RSM.esc(type.charAt(0)) : RSM.wn(type, type.charAt(0)); };
  RSM.shortTypeOption = function (tab) {
    return { label: '「譜面」を1文字（B / N / H / A / L）で表示（PC。スマホはいつも1文字）', get: function () { return RSM.shortType(tab); },
      set: function (on) { RSM.save('shortType.' + tab, on ? '1' : '0'); } };
  };
  /* クリアマークの表記 on a PC (0 フル, 1 短縮1 FULLCOMBO, 2 短縮2 FC; like the client, 短縮1 at first). A phone keeps its short marks */
  var MARK_SHORT1 = { 'ASSIST CLEAR': 'ASSIST', 'EASY CLEAR': 'EASY', 'HARD CLEAR': 'HARD', 'EXHARD CLEAR': 'EXHARD', 'FULLCOMBO CLEAR': 'FULLCOMBO',
    'PERFECT CLEAR': 'PERFECT', '段位Gクリア': '段位G' };
  var MARK_SHORT2 = { 'NO PLAY': 'NP', 'LOCKED': '未解禁', 'NOT DISPLAYED': '非表示', 'FAILED': 'F', 'ASSIST CLEAR': 'AC', 'EASY CLEAR': 'EC', 'CLEAR': 'CL',
    'HARD CLEAR': 'HC', 'EXHARD CLEAR': 'EXH', 'FULLCOMBO CLEAR': 'FC', 'PERFECT CLEAR': 'PFC', '段位Gクリア': '段位G' };
  RSM.markStyle = function () { var v = RSM.load('clearMarkStyle'); return v === '0' ? 0 : v === '2' ? 2 : 1; };
  RSM.markText = function (mark) {
    if (mark == null) { return ''; }
    var st = RSM.markStyle();
    return st === 1 ? MARK_SHORT1[mark] || mark : st === 2 ? MARK_SHORT2[mark] || mark : mark;
  };
  /* NOT DISPLAYED (a song the song select doesn't show) as a narrow ! with the explanation on hover, and in the toast on a tap */
  var ND_TEXT = 'NOT DISPLAYED: 選曲画面に出ない曲（ゲームの解禁データに無い曲）';
  var ND_HTML = '<span class="nd" title="' + ND_TEXT + '">!</span>';
  /* A clear mark cell: the style on a PC, the short mark on a phone */
  RSM.markHtml = function (mark) { return mark == null ? '' : mark === 'NOT DISPLAYED' ? ND_HTML : RSM.wn(RSM.markText(mark), RSM.shortMark(mark)); };
  /* A DJ LEVEL cell (NO PLAY is NP on a phone) */
  RSM.djHtml = function (dl) { return dl == null ? '' : dl === 'NOT DISPLAYED' ? ND_HTML : RSM.wn(dl, RSM.shortMark(dl)); };
  document.addEventListener('click', function (e) {
    var nd = e.target.closest && e.target.closest('.nd');
    if (nd && RSM.toast) { RSM.toast(ND_TEXT); }
  });
  RSM.markOption = {
    label: 'クリアマークの表記（PC）', choices: ['フル（FULLCOMBO CLEAR）', '短縮1（FULLCOMBO）', '短縮2（FC）'],
    get: function () { return RSM.markStyle(); }, set: function (v) { RSM.save('clearMarkStyle', v); }
  };

  /* The lamp mark of a chart (as the folder lamps, and the client's ListLamps): the clear lamp bar and the DJ LEVEL */
  var MARK_RANK = { 'FAILED': 1, 'ASSIST CLEAR': 2, 'EASY CLEAR': 3, 'CLEAR': 4, 'HARD CLEAR': 5, 'EXHARD CLEAR': 6, 'FULLCOMBO CLEAR': 7, 'PERFECT CLEAR': 7 };
  var DJ_RANK = { 'F': 1, 'E': 2, 'D': 3, 'C': 4, 'B': 5, 'A': 6, 'AA': 7, 'AAA': 8, 'MAX': 10 };
  RSM.lampIcon = function (mark, dl, maxMinus) {
    var l = MARK_RANK[mark] || 0, d = dl === 'AAA' && maxMinus ? 9 : DJ_RANK[dl] || 0;
    return '<span class="fl" title="' + RSM.esc(mark || '') + (dl ? '　' + RSM.esc(dl) + (d === 9 ? '（MAX-）' : '') : '') + '">'
      + '<i class="bar' + (l ? ' l' + l : '') + '"></i>' + (d ? '<b class="d' + d + '">' + (d === 9 ? 'AAA' : RSM.esc(dl)) + '</b>' : '') + '</span>';
  };
  /* A score cell as the client's ライバル比較 / AC比較: the mark, the EX score and (gap given) the gap: (+14) blue ahead, red behind */
  RSM.scoreCell = function (mark, dl, maxMinus, ex, gap) {
    return '<span class="sc">' + RSM.lampIcon(mark, dl, maxMinus) + '<span class="sc-ex">' + (ex > 0 ? ex : '') + '</span>'
      + (gap === undefined ? '' : '<span class="sc-gap' + (gap > 0 ? ' up' : gap < 0 ? ' down' : '') + '">'
        + (gap == null ? '' : '(' + (gap > 0 ? '+' : '') + gap + ')') + '</span>') + '</span>';
  };

  /* The chart of a song and difficulty (the song columns of the updates, the plays and AC比較) */
  var chartByKey = {};
  RSM.charts.forEach(function (r) { if (r.side === 'SP' || r.side === 'DP') { chartByKey[r.songId + r.diff] = r; } });
  RSM.chartOf = function (songId, diff) { return chartByKey[songId + diff] || null; };
  /* The song columns for rows of another kind: chart(r) gives the chart (RSM.charts) or null */
  RSM.songCols = function (chart) {
    function v(f, empty) { return function (r) { var c = chart(r); return c ? f(c) : empty; }; }
    return {
      artist: { id: 'アーティスト', h: 'アーティスト', cls: 'artist', key: v(function (c) { return c.artist.toLowerCase(); }, ''), html: v(function (c) { return RSM.esc(c.artist); }, '') },
      bpm: { id: 'BPM', h: 'BPM', cls: 'r', key: v(function (c) { return c.bpmMax; }, -1), html: v(function (c) { return RSM.esc(c.bpm); }, '') },
      series: { id: '登場作品', h: '登場作品', key: v(function (c) { return c.seriesNo; }, -1), html: v(function (c) { return RSM.esc(c.seriesName); }, '') },
      rate: { id: 'クリアレート', h: 'クリアレート', cls: 'r', key: v(function (c) { return c.rate == null ? -1 : c.rate; }, -1),
        html: v(function (c) { return c.rate == null ? '' : c.rate.toFixed(2) + '%'; }, '') }
    };
  };

  /* ---- 表示設定: the columns of a list, chosen and ordered by the viewer, a set for a PC and one for a phone ----
     RSM.colSet(key, caption, opts): opts.ids() = every column id the list can have, in the default order (a PC's); opts.required, opts.off
     (off at first on a PC), opts.phone (shown at first on a phone, in that order; the rest after them, off); opts.names = { id: name in the
     window }; opts.options = [{ label, get, set } | { label, choices, get, set }]; opts.onChange() redraws the list.
     set.shown(cols) = the columns (with ids) of cols shown, in the chosen order. Kept as cols.<key> = { pc: { order, hidden }, phone: ... }.
     A column new to a kept order goes right after the nearest column before it in the default order (like the client) */
  var phoneMq = window.matchMedia('(max-width: 760px)');
  RSM.isPhone = function () { return phoneMq.matches; };
  /* The EX score short in headings and texts ("EX" alone reads as EXHARD; the client's ColumnLayout.ExShort) */
  RSM.EX = 'EXSc';
  /* Column ids renamed: a kept order reads the old id as the new one (as the client) */
  var RENAMED = { 'INF EX': 'INF EXSc', 'AC EX': 'AC EXSc', 'EX差（INF−AC）': 'EXSc差（INF−AC）',
    'DJ LEVEL': 'DJ LV', 'INF DJ LEVEL': 'INF DJ LV', 'AC DJ LEVEL': 'AC DJ LV' };
  function renamed(list) { return (list || []).map(function (id) { return RENAMED[id] || id; }); }
  RSM.colSets = {};
  RSM.colSet = function (key, caption, opts) {
    var set = { key: key, caption: caption, opts: opts };
    /* opts.table: the list's table, whose headings can be dragged */
    if (opts.table) { opts.table.dataset.cols = key; RSM.headerDrag(opts.table); }
    function kept() { try { return JSON.parse(RSM.load('cols.' + key) || '{}') || {}; } catch (e) { return {}; } }
    function req(id) { return (opts.required || []).indexOf(id) >= 0; }
    function defaults(mode) {
      var ids = opts.ids();
      if (mode !== 'phone') { return { order: ids, hidden: ids.filter(function (id) { return (opts.off || []).indexOf(id) >= 0; }) }; }
      var first = (opts.phone || []).filter(function (id) { return ids.indexOf(id) >= 0; });
      var rest = ids.filter(function (id) { return first.indexOf(id) < 0; });
      return { order: first.concat(rest), hidden: rest };
    }
    /* [{ id, shown, required }] in the kept order */
    set.arrange = function (mode) {
      var def = defaults(mode), k = kept()[mode], ids = def.order;
      if (k) { k = { order: renamed(k.order), hidden: renamed(k.hidden) }; }
      var order;
      if (!k || !k.order) { order = ids.slice(); } else {
        order = k.order.filter(function (id, i) { return ids.indexOf(id) >= 0 && k.order.indexOf(id) === i; });
        ids.forEach(function (id, i) {
          if (order.indexOf(id) >= 0) { return; }
          var at = 0;
          for (var j = i - 1; j >= 0; j--) { var q = order.indexOf(ids[j]); if (q >= 0) { at = q + 1; break; } }
          order.splice(at, 0, id);
        });
      }
      return order.map(function (id) {
        var hidden = k && k.order && k.order.indexOf(id) >= 0 ? (k.hidden || []).indexOf(id) >= 0 : def.hidden.indexOf(id) >= 0;
        return { id: id, shown: req(id) || !hidden, required: req(id) };
      });
    };
    set.save = function (mode, list) {
      var all = kept();
      all[mode] = { order: list.map(function (x) { return x.id; }), hidden: list.filter(function (x) { return !x.shown; }).map(function (x) { return x.id; }) };
      RSM.save('cols.' + key, JSON.stringify(all));
    };
    set.reset = function (mode) {
      var all = kept();
      delete all[mode];
      RSM.save('cols.' + key, JSON.stringify(all));
    };
    set.shown = function (cols) {
      var byId = {};
      cols.forEach(function (c) { byId[RSM.colId(c)] = c; });
      return set.arrange(RSM.isPhone() ? 'phone' : 'pc').filter(function (x) { return x.shown && byId[x.id]; }).map(function (x) { return byId[x.id]; });
    };
    RSM.colSets[key] = set;
    return set;
  };
  /* Moving a column by dragging its heading onto another (a PC: phones have no drag and drop; ↑ ↓ in the window there): the column goes
     before or after the one dropped on (by the half of it), kept in the set of the width now. table.dataset.cols names the set,
     table.colsShown has the columns drawn (index = the th's data-c); headings without draggable (🔗, 画像) don't move and take no drop */
  RSM.headerDrag = function (table) {
    var from = null;
    function th(e) { var t = e.target.closest && e.target.closest('th[draggable]'); return t && table.tHead.contains(t) ? t : null; }
    function clear() { Array.prototype.forEach.call(table.tHead.querySelectorAll('.drop-before, .drop-after'), function (t) { t.classList.remove('drop-before', 'drop-after'); }); }
    function after(t, e) { var b = t.getBoundingClientRect(); return e.clientX > b.left + b.width / 2; }
    table.tHead.addEventListener('dragstart', function (e) {
      var t = th(e);
      if (!t) { return; }
      from = RSM.colId(table.colsShown[+t.dataset.c]);
      e.dataTransfer.effectAllowed = 'move';
      try { e.dataTransfer.setData('text/plain', from); } catch (err) { /* old browsers */ }
      t.classList.add('dragging');
    });
    table.tHead.addEventListener('dragover', function (e) {
      var t = th(e);
      if (!t || from == null) { return; }
      e.preventDefault();
      e.dataTransfer.dropEffect = 'move';
      clear();
      t.classList.add(after(t, e) ? 'drop-after' : 'drop-before');
    });
    table.tHead.addEventListener('dragleave', function (e) { if (!table.tHead.contains(e.relatedTarget)) { clear(); } });
    table.tHead.addEventListener('drop', function (e) {
      var t = th(e), id = from;
      clear();
      from = null;
      if (!t || id == null) { return; }
      e.preventDefault();
      var to = RSM.colId(table.colsShown[+t.dataset.c]);
      if (to === id) { return; }
      var set = RSM.colSets[table.dataset.cols], mode = RSM.isPhone() ? 'phone' : 'pc', list = set.arrange(mode);
      var x = list.splice(list.map(function (y) { return y.id; }).indexOf(id), 1)[0];
      var at = list.map(function (y) { return y.id; }).indexOf(to) + (after(t, e) ? 1 : 0);
      list.splice(at, 0, x);
      set.save(mode, list);
      if (set.opts.onChange) { set.opts.onChange(); }
    });
    table.tHead.addEventListener('dragend', function () {
      from = null;
      clear();
      Array.prototype.forEach.call(table.tHead.querySelectorAll('.dragging'), function (t) { t.classList.remove('dragging'); });
    });
  };

  /* A change of the width: the tabs redraw themselves */
  RSM.onPhoneChange = function (f) { if (phoneMq.addEventListener) { phoneMq.addEventListener('change', f); } else if (phoneMq.addListener) { phoneMq.addListener(f); } };

  /* The window: PC / スマホ (the side of the width now at first), the columns with a check and ↑ ↓, the options under them.
     Each change is kept and drawn at once */
  var colSetOpen = null, colMode = 'pc';
  function renderColDialog() {
    var set = colSetOpen, list = set.arrange(colMode), names = set.opts.names || {};
    RSM.seg(RSM.$('colMode'), colMode, function (v) { colMode = v; renderColDialog(); });
    RSM.$('colList').innerHTML = list.map(function (x, i) {
      return '<li data-i="' + i + '"><label><input type="checkbox"' + (x.shown ? ' checked' : '') + (x.required ? ' disabled' : '') + '> '
        + RSM.esc(names[x.id] || x.id) + (x.required ? ' <span class="note">（必須）</span>' : '') + '</label>'
        + '<button type="button" class="mv" data-d="-1"' + (i === 0 ? ' disabled' : '') + ' title="上へ" aria-label="上へ">↑</button>'
        + '<button type="button" class="mv" data-d="1"' + (i === list.length - 1 ? ' disabled' : '') + ' title="下へ" aria-label="下へ">↓</button></li>';
    }).join('');
    var opts = set.opts.options || [];
    RSM.$('colOptions').innerHTML = opts.map(function (o, i) {
      return o.choices
        ? '<label class="opt">' + RSM.esc(o.label) + ' <select data-o="' + i + '">' + o.choices.map(function (c, j) {
          return '<option value="' + j + '"' + (o.get() === j ? ' selected' : '') + '>' + RSM.esc(c) + '</option>'; }).join('') + '</select></label>'
        : '<label class="opt"><input type="checkbox" data-o="' + i + '"' + (o.get() ? ' checked' : '') + '> ' + RSM.esc(o.label) + '</label>';
    }).join('');
    RSM.$('colOptions').hidden = !opts.length;
  }
  /* Every list redraws (the clear mark style is shared by the tabs) */
  function colChanged() {
    renderColDialog();
    Object.keys(RSM.colSets).forEach(function (k) { if (RSM.colSets[k].opts.onChange) { RSM.colSets[k].opts.onChange(); } });
  }
  RSM.openCols = function (key) {
    colSetOpen = RSM.colSets[key];
    if (!colSetOpen) { return; }
    colMode = RSM.isPhone() ? 'phone' : 'pc';
    RSM.$('colTitle').textContent = '表示設定（' + colSetOpen.caption + '）';
    renderColDialog();
    RSM.$('colDialog').hidden = false;
  };
  RSM.$('colList').addEventListener('change', function (e) {
    var li = e.target.closest('li');
    if (!li) { return; }
    var list = colSetOpen.arrange(colMode);
    list[+li.dataset.i].shown = e.target.checked;
    colSetOpen.save(colMode, list);
    colChanged();
  });
  RSM.$('colList').addEventListener('click', function (e) {
    var b = e.target.closest('button.mv');
    if (!b) { return; }
    var i = +b.closest('li').dataset.i, j = i + Number(b.dataset.d), list = colSetOpen.arrange(colMode);
    if (j < 0 || j >= list.length) { return; }
    var x = list.splice(i, 1)[0];
    list.splice(j, 0, x);
    colSetOpen.save(colMode, list);
    colChanged();
    var btn = RSM.$('colList').querySelector('li[data-i="' + j + '"] button.mv[data-d="' + b.dataset.d + '"]');
    if (btn && !btn.disabled) { btn.focus(); }
  });
  RSM.$('colOptions').addEventListener('change', function (e) {
    var o = (colSetOpen.opts.options || [])[+e.target.dataset.o];
    if (!o) { return; }
    o.set(o.choices ? Number(e.target.value) : e.target.checked);
    colChanged();
  });
  RSM.$('colReset').addEventListener('click', function () { colSetOpen.reset(colMode); colChanged(); });
  function closeCols() { RSM.$('colDialog').hidden = true; }
  RSM.$('colClose').addEventListener('click', closeCols);
  RSM.$('colOk').addEventListener('click', closeCols);
  RSM.$('colDialog').addEventListener('click', function (ev) { if (ev.target === this) { closeCols(); } });
  document.addEventListener('keydown', function (ev) { if (ev.key === 'Escape' && !RSM.$('colDialog').hidden) { closeCols(); } });
  document.addEventListener('click', function (ev) {
    var b = ev.target.closest && ev.target.closest('button[data-cols]');
    if (b) { RSM.openCols(b.dataset.cols); }
  });

  /* Chart list dialog (a statistics cell; the AC比較 lamp table passes its own columns and row class) */
  var dlgState = { sort: -1, desc: false }, dlgRows = [];
  var DLG_COLS = ['title', 'type', 'level', 'series', 'rate', 'mark', 'djLevel', 'ex', 'djp', 'count', 'miss'].map(function (k) { return RSM.col[k]; });
  var dlgCols = DLG_COLS, dlgRowClass = RSM.dimRow;
  function renderDialog() { RSM.table(RSM.$('dlgTable'), dlgCols, dlgRows, dlgState, renderDialog, dlgRowClass); }
  /* link (optional): the address of the window (without #, the tab's address with its cell: #ac/.../cell=HC.EX). While the window is
     open the address is that one, and a 🔗 in the title bar copies it; closing puts the tab's address back (as the 自己ベスト更新 rows) */
  var dlgBack = null;
  RSM.showCharts = function (title, rows, cols, rowClass, link) {
    dlgCols = cols || DLG_COLS;
    dlgRowClass = cols ? rowClass : RSM.dimRow;
    dlgRows = rows.slice().sort(RSM.byTitle);
    dlgState = { sort: -1, desc: false };
    RSM.$('dlgTitle').textContent = title + '（' + rows.length + ' 譜面）';
    RSM.$('dlgLink').hidden = !link;
    if (dlgBack == null && link) { dlgBack = location.hash; }
    if (link) { history.replaceState(null, '', '#' + link); }
    renderDialog();
    RSM.$('dialog').hidden = false;
    RSM.$('dialog').querySelector('.dlg-body').scrollTop = 0;
  };
  RSM.$('dlgLink').addEventListener('click', function () {
    RSM.copyText(location.href, function (ok) {
      RSM.toast(ok ? 'この譜面一覧へのリンクをコピーしました' : 'コピーできませんでした。アドレス欄の URL がこの譜面一覧へのリンクです');
    });
  });
  function closeDialog() {
    RSM.$('dialog').hidden = true;
    if (dlgBack != null) { history.replaceState(null, '', dlgBack || location.pathname + location.search); dlgBack = null; }
  }
  RSM.$('dlgClose').addEventListener('click', closeDialog);
  RSM.$('dialog').addEventListener('click', function (e) { if (e.target === this) { closeDialog(); } });
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape' && !RSM.$('dialog').hidden) { closeDialog(); } });

  /* A tap on text cut with "…" (the song title, the artist, a comment, a dialog's or image's caption) shows it whole
     in the toast, in place of the row's own action; only on a phone or a touch screen, where there is no hover tooltip */
  var TRUNCATED = 'td.title, td.artist, td.comment span, .dlg-bar span, .lb-caption';
  var touch = window.matchMedia('(max-width: 760px), (hover: none)');
  document.addEventListener('click', function (e) {
    if (!touch.matches || !e.target.closest) { return; }
    var el = e.target.closest(TRUNCATED);
    if (!el || el.scrollWidth <= el.clientWidth + 1 || window.getSelection().toString()) { return; }
    var text = el.textContent.trim();
    if (!text || !RSM.toast) { return; }
    e.stopPropagation();
    e.preventDefault();
    RSM.toast(text);
  }, true);

  /* The header's ⓘ: what this page is, the version of Beat Ledger that wrote it and where it lives */
  RSM.$('about').addEventListener('click', function () {
    var url = 'https://github.com/kun-9821/beat-ledger';
    RSM.$('aboutBody').innerHTML = '<p class="about-name">Score Page Static HTML</p>'
      + '<p>Generated by <b>' + RSM.esc((window.RSM_META || {}).app || 'Beat Ledger') + '</b>（MIT License）<br><a href="' + url + '" target="_blank" rel="noopener">' + url + '</a></p>'
      + (RSM.tables.length ? '<p><button type="button" class="linkbtn" id="about-tables">外部難易度表の出典と謝辞</button></p>' : '')
      + '<p class="note">beatmania IIDX INFINITAS の記録から作った非公式のページで、KONAMI とは関係ありません。<br>'
      + '当ページは外部のライブラリ・フォント・解析ツールを使わず、読み込むのはこのサイトの中のファイルのみです。</p>';
    if (RSM.tables.length) { RSM.$('about-tables').onclick = function () { closeAbout(); RSM.$('tables-about').click(); }; }
    RSM.$('aboutDialog').hidden = false;
  });
  function closeAbout() { RSM.$('aboutDialog').hidden = true; }
  RSM.$('aboutClose').addEventListener('click', closeAbout);
  RSM.$('aboutDialog').addEventListener('click', function (e) { if (e.target === this) { closeAbout(); } });
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape') { closeAbout(); } });

  /* The header's 難易度表について (when the export has tables): where the values come from, and thanks */
  if (RSM.tables.length) {
    RSM.$('tables-about').hidden = false;
    RSM.$('tables-about').addEventListener('click', function () {
      RSM.$('tablesBody').innerHTML = '<p>曲スコア一覧などの「外部難易度表」のフォルダと、Lv の右の列は、次の難易度表の評価です。</p><ul>'
        + RSM.tables.map(function (t) {
          return '<li><b>' + (t.url ? '<a href="' + RSM.esc(t.url) + '" target="_blank" rel="noopener">' + RSM.esc(t.name) + '</a>' : RSM.esc(t.name)) + '</b>'
            + (t.target ? '（' + RSM.esc(t.target) + '）' : '') + (t.desc ? ': ' + RSM.esc(t.desc) : '')
            + '<br><span class="note">' + RSM.esc(t.imported) + ' 時点の値' + (t.url ? '　' + RSM.esc(t.url) : '') + '</span></li>';
        }).join('') + '</ul>'
        + '<p>難易度表を作成・公開し、評価を続けてくださっている各サイトの運営者の皆様と、評価にご協力いただいている皆様に、心より感謝申し上げます。'
        + '評価の内容はそれぞれのサイトに帰属します。ここに載せているのは記載の日付時点の値ですので、最新の評価は各サイトをご覧ください。</p>';
      RSM.$('tablesDialog').hidden = false;
    });
    function closeTables() { RSM.$('tablesDialog').hidden = true; }
    RSM.$('tablesClose').addEventListener('click', closeTables);
    RSM.$('tablesDialog').addEventListener('click', function (e) { if (e.target === this) { closeTables(); } });
    document.addEventListener('keydown', function (e) { if (e.key === 'Escape') { closeTables(); } });
  }

  /* The DOUBLE BATTLE check in the header: shown when the export has DB; a change reloads the page */
  if (RSM.hasDb && RSM.playSides.length) {
    RSM.$('db-toggle').hidden = false;
    RSM.$('db-show').checked = RSM.showDb;
    RSM.$('db-show').addEventListener('change', function () {
      try { RSM.save(DB_KEY, this.checked ? '1' : '0'); } catch (e) { /* only for this visit */ }
      location.reload();
    });
  }
  Array.prototype.forEach.call(document.querySelectorAll('.db-only'), function (el) { if (!RSM.showDb) { el.remove(); } });
  /* SP / DP not exported: their side buttons (AC比較) and their choices of 種別 (自己ベスト更新, プレー履歴) go */
  ['SP', 'DP'].filter(function (s) { return !RSM.exported(s); }).forEach(function (s) {
    Array.prototype.forEach.call(document.querySelectorAll('#ac-side button[data-v="' + s + '"], #pb-side option, #pl-side option'), function (el) {
      if ((el.dataset.v || el.value) === s) { el.remove(); }
    });
  });

  /* The address: #<tab>/<arg>/... ; tabs call RSM.setHash when their state changes */
  RSM.setHash = function (parts) {
    var h = parts.filter(function (p) { return p != null && p !== ''; }).join('/');
    history.replaceState(null, '', h ? '#' + h : location.pathname + location.search);
  };
})();
