/* Shared by the tabs: the chart model built from data/charts.js + data/scores.js, the folder tree, the chart list dialog, helpers */
(function () {
  'use strict';
  var C = window.RSM_CHARTS || { sides: [], chartTypes: [], diffLetters: '', clearMarks: [], djLevels: [], series: {}, songs: [], charts: [], groups: [] };
  var S = window.RSM_SCORES || { scores: [], groups: [] };
  /* DOUBLE BATTLE (data/db.js, null when the client doesn't show DB): the bests by category */
  var D = window.RSM_DB || null;
  var RSM = window.RSM = { tabs: {} };

  /* DOUBLE BATTLE shown: the viewer's choice (remembered), shown at first when the export has it */
  var DB_KEY = 'rsm.showDb';
  RSM.hasDb = !!D;
  RSM.showDb = RSM.hasDb;
  try { var dbSaved = localStorage.getItem(DB_KEY); if (RSM.hasDb && (dbSaved === '0' || dbSaved === '1')) { RSM.showDb = dbSaved === '1'; } } catch (e) { /* no storage */ }
  RSM.dbNames = {};
  if (D) { D.categories.forEach(function (c) { RSM.dbNames[c[0]] = c[1]; }); }
  RSM.isDb = function (side) { return RSM.dbNames.hasOwnProperty(side); };
  /* The play sides of the score list and the statistics: SP, DP, then the DB categories when shown */
  RSM.sides = function () { return ['SP', 'DP'].concat(RSM.showDb ? D.categories.map(function (c) { return c[0]; }) : []); };
  RSM.sideName = function (side) { return RSM.dbNames[side] || side; };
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
  RSM.markClass = function (mark) { return MARK_LAMP[mark] ? 'lamp-' + MARK_LAMP[mark] : ''; };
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
        cols.push({ h: RSM.esc(c.h), cls: c.r ? 'r' : '', key: function (r) { return cellKey(cell(r)); },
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

  /* Sortable table: cols = [{ h, cls, key(r), html(r), td(r) }], state = { sort, desc }; rows already filtered */
  RSM.table = function (table, cols, rows, state, onSort, rowClass) {
    var dir = state.desc ? -1 : 1;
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
      return '<th data-c="' + i + '"' + (c.cls === 'r' || c.cls === 'c' ? ' class="' + c.cls + '"' : '') + '>' + c.h + arrow + '</th>';
    }).join('') + '</tr>';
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
      onSort();
    };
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
    djLevel: { h: RSM.wn('DJ LEVEL', 'DJ'), key: function (r) { return RSM.djLevels.indexOf(r.dl); }, html: function (r) { return RSM.wn(r.dl, RSM.shortMark(r.dl)); }, td: function (r) { return RSM.maxMinus(r) ? 'maxm' : ''; } },
    djpm: { h: RSM.wn('DJ LEVEL±', 'DJ±'), key: nextGap, html: RSM.djPlusMinus },
    ex: { h: RSM.wn('EXスコア', 'EX'), cls: 'r', key: function (r) { return r.ex == null ? -1 : r.ex; }, html: function (r) { return RSM.played(r) && r.ex != null ? r.ex : ''; } },
    count: { h: 'クリア/プレー', cls: 'r', key: function (r) { return r.pc == null ? -1 : r.pc; }, html: function (r) { return r.pc > 0 ? r.cc + '/' + r.pc : ''; } },
    pg: { h: 'PG', cls: 'r', key: function (r) { return r.pg == null ? -1 : r.pg; }, html: function (r) { return dash(r, r.pg); } },
    gr: { h: 'GR', cls: 'r', key: function (r) { return r.gr == null ? -1 : r.gr; }, html: function (r) { return dash(r, r.gr); } },
    miss: { h: RSM.wn('ミスカウント', 'ミス'), cls: 'r', key: function (r) { return r.miss == null ? 1e9 : r.miss; }, html: function (r) { return dash(r, r.miss); } },
    bad: { h: 'BAD', cls: 'r', key: function (r) { return r.bad == null ? -1 : r.bad; }, html: function (r) { return dash(r, r.bad); } },
    poor: { h: 'POOR', cls: 'r', key: function (r) { return r.poor == null ? -1 : r.poor; }, html: function (r) { return dash(r, r.poor); } },
    djp: { h: 'DJ POINT', cls: 'r', key: function (r) { return r.djp == null ? -1 : r.djp; }, html: function (r) { return djp(r.djp, r.best); } },
    sdjp: { h: '曲DJP', cls: 'r', key: function (r) { return r.sdjp == null ? -1 : r.sdjp; }, html: function (r) { return djp(r.sdjp, false); } }
  };
  RSM.dimRow = function (r) { return RSM.unlocked(r) ? '' : 'dim'; };

  /* Chart list dialog (a statistics cell; the AC比較 lamp table passes its own columns and row class) */
  var dlgState = { sort: -1, desc: false }, dlgRows = [];
  var DLG_COLS = ['title', 'type', 'level', 'series', 'rate', 'mark', 'djLevel', 'ex', 'djp', 'count', 'miss'].map(function (k) { return RSM.col[k]; });
  var dlgCols = DLG_COLS, dlgRowClass = RSM.dimRow;
  function renderDialog() { RSM.table(RSM.$('dlgTable'), dlgCols, dlgRows, dlgState, renderDialog, dlgRowClass); }
  RSM.showCharts = function (title, rows, cols, rowClass) {
    dlgCols = cols || DLG_COLS;
    dlgRowClass = cols ? rowClass : RSM.dimRow;
    dlgRows = rows.slice().sort(RSM.byTitle);
    dlgState = { sort: -1, desc: false };
    RSM.$('dlgTitle').textContent = title + '（' + rows.length + ' 譜面）';
    renderDialog();
    RSM.$('dialog').hidden = false;
    RSM.$('dialog').querySelector('.dlg-body').scrollTop = 0;
  };
  function closeDialog() { RSM.$('dialog').hidden = true; }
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
  if (RSM.hasDb) {
    RSM.$('db-toggle').hidden = false;
    RSM.$('db-show').checked = RSM.showDb;
    RSM.$('db-show').addEventListener('change', function () {
      try { localStorage.setItem(DB_KEY, this.checked ? '1' : '0'); } catch (e) { /* only for this visit */ }
      location.reload();
    });
  }
  Array.prototype.forEach.call(document.querySelectorAll('.db-only'), function (el) { if (!RSM.showDb) { el.remove(); } });

  /* The address: #<tab>/<arg>/... ; tabs call RSM.setHash when their state changes */
  RSM.setHash = function (parts) {
    var h = parts.filter(function (p) { return p != null && p !== ''; }).join('/');
    history.replaceState(null, '', h ? '#' + h : location.pathname + location.search);
  };
})();
