/* AC比較 tab: the arcade scores (data/ac.js, the charts of each version in data/ac-NN.js, loaded when chosen) beside the INFINITAS charts,
   as on the client's AC比較 tab: folder tree counted with the chosen filter, the chart list (INF on the left, AC on the right) and the lamp table */
(function () {
  'use strict';
  var RSM = window.RSM, $ = RSM.$, esc = RSM.esc;
  /* Neither SP nor DP exported (DOUBLE BATTLE only): no AC比較 tab */
  if (!RSM.playSides.length) {
    $('tab-ac').remove();
    var tabButton = $('tabs').querySelector('[data-tab="ac"]');
    if (tabButton) { tabButton.remove(); }
    return;
  }
  var A = window.RSM_AC || { lamps: [], matches: [], versions: [] };
  window.RSM_AC_DATA = window.RSM_AC_DATA || {};
  var MATCH_JA = { alias: '別名', user: '別名（ユーザー）', normalized: '機械的な正規化', duplicate: '重複（INF の同じ曲に別の AC の曲名）' };
  /* Lamp code → clear mark, and the clear mark's rank (PERFECT counts as FULL COMBO: the arcade CSV has no PERFECT) */
  var LAMP_MARK = { NP: 'NO PLAY', F: 'FAILED', AC: 'ASSIST CLEAR', EC: 'EASY CLEAR', NC: 'CLEAR', HC: 'HARD CLEAR', EX: 'EXHARD CLEAR', FC: 'FULLCOMBO CLEAR' };
  var MARK_RANK = { 'PERFECT CLEAR': 7, 'FULLCOMBO CLEAR': 7, 'EXHARD CLEAR': 6, 'HARD CLEAR': 5, 'CLEAR': 4, 'EASY CLEAR': 3, 'ASSIST CLEAR': 2, 'FAILED': 1 };
  function at(a, i) { return a && a[i] !== undefined ? a[i] : null; }

  /* key: its name in the address (#ac/33/SP/list/f12/SPA/ac-better), kept when the list changes */
  var PRESETS = [
    { key: 'all', name: 'すべての譜面', f: function (r, inf) { return inf || r.inAc; } },
    { key: 'both', name: 'INF・AC の両方にある譜面', f: function (r, inf) { return inf && r.inAc; } },
    { key: 'inf-better', name: 'クリアランプ: INF の方が良い', f: function (r, inf) { return inf && r.inAc && r.infRank > r.acRank; } },
    { key: 'ac-better', name: 'クリアランプ: AC の方が良い', f: function (r, inf) { return inf && r.inAc && r.acRank > r.infRank; } },
    { key: 'same', name: 'クリアランプ: 同じ（未プレー同士を除く）', f: function (r, inf) { return inf && r.inAc && r.infRank === r.acRank && r.infRank > 0; } },
    { key: 'ex-inf', name: 'EXスコア: INF の方が上', f: function (r, inf) { return inf && r.inAc && r.ex > 0 && r.acEx > 0 && r.ex > r.acEx; } },
    { key: 'ex-ac', name: 'EXスコア: AC の方が上', f: function (r, inf) { return inf && r.inAc && r.ex > 0 && r.acEx > 0 && r.acEx > r.ex; } },
    { key: 'inf-only', name: 'INF だけにある譜面', f: function (r, inf) { return inf && !r.inAc; } },
    { key: 'ac-only', name: 'AC だけにある譜面', f: function (r, inf) { return r.inAc && !inf; } }
  ];

  var phone = window.matchMedia('(max-width: 760px)');
  var state = { ver: A.versions.length ? A.versions[0].no : null, side: RSM.playSides[0], view: 'list', preset: 0, hidden: false, played: true, cell: null, scope: 'all', sel: '', open: {}, sortId: null, desc: false };
  var cache = {};

  function version(no) { return A.versions.filter(function (v) { return v.no === no; })[0]; }
  function onInf(r) { return r.inInf && (state.hidden || !r.infHidden); }

  /* Songs of charts.js by id (for arcade-only charts of songs INFINITAS has) */
  var songs = {};
  RSM.charts.forEach(function (c) { if (!songs[c.songId]) { songs[c.songId] = c; } });

  /* Rows of one version and side: every INFINITAS chart of the side (with the arcade chart when there is one), then the arcade-only charts */
  function rowsOf(no, side) {
    var key = no + side;
    if (cache[key]) { return cache[key]; }
    var V = window.RSM_AC_DATA[no], D = V[side], series = V.series || {};
    var acByChart = {};
    D.inf.forEach(function (a) { acByChart[a[0]] = a; });
    function ac(r, a, lvIdx) {
      var lamp = A.lamps[at(a, lvIdx + 3)] || 'NP';
      r.inAc = true; r.acLevel = at(a, lvIdx); r.acEx = at(a, lvIdx + 1); r.acMiss = at(a, lvIdx + 2);
      r.acCm = LAMP_MARK[lamp]; r.acRank = A.lamps.indexOf(lamp); r.acDl = at(a, lvIdx + 4) == null ? null : RSM.djLevels[a[lvIdx + 4]];
    }
    var rows = [], byChart = {};
    RSM.sideCharts(side).forEach(function (c) {
      var hidden = !RSM.unlocked(c);
      var r = {
        i: c.i, k: null, title: c.title, typeIdx: c.typeIdx, type: c.type, seriesNo: c.seriesNo, seriesName: c.seriesName, songKey: c.songId,
        best: c.best, inInf: true, infHidden: hidden, level: c.level, notes: c.notes, cm: c.cm, dl: c.dl, ex: c.ex, miss: c.miss, infRank: hidden ? 0 : MARK_RANK[c.cm] || 0,
        inAc: false, acRank: null, acTitle: null, match: null
      };
      var a = acByChart[c.i];
      if (a) { ac(r, a, 1); r.acTitle = at(a, 6); r.match = A.matches[at(a, 7) || 0]; }
      rows.push(r);
      byChart[c.i] = r;
    });
    var only = D.only.map(function (a, k) {
      var song = a[0] != null ? songs[a[0]] : null, typeIdx = a[1];
      var title = song ? song.title : a[8];
      var r = {
        i: null, k: k, title: title, typeIdx: typeIdx, type: RSM.chartTypes[typeIdx], seriesNo: a[7],
        seriesName: song ? song.seriesName : series[a[7]] || RSM.seriesName(a[7]), songKey: a[0] != null ? a[0] : 'ac:' + a[8],
        best: false, inInf: false, infHidden: false, level: null, cm: null, dl: null, ex: null, miss: null, infRank: 0,
        acTitle: song ? at(a, 8) : null, match: A.matches[at(a, 9) || 0]
      };
      ac(r, a, 2);
      rows.push(r);
      return r;
    });
    /* Each song's highest chart type on either side (an arcade-only LEGGENDARIA too) */
    var topType = {};
    rows.forEach(function (r) { if (topType[r.songKey] == null || r.typeIdx > topType[r.songKey]) { topType[r.songKey] = r.typeIdx; } });
    return (cache[key] = { rows: rows, byChart: byChart, only: only, folders: D.folders || {}, topType: topType });
  }

  /* The rows of a folder key (g<id>: every chart of the side, f<id>: the folder) */
  function folderRows(data, key) {
    var f = RSM.findFolder(key);
    if (!f) { return []; }
    if (!f.folder) { return data.rows; }
    var list = [];
    f.folder.charts.forEach(function (i) { if (data.byChart[i]) { list.push(data.byChart[i]); } });
    var prev = -1;
    (data.folders[f.folder.id] || []).forEach(function (t) {
      if (t > 0) { prev += t; list.push(data.only[prev]); } else { for (var n = 0; n < -t; n++) { list.push(data.only[++prev]); } }
    });
    return list;
  }

  /* "INF 全 N曲 n譜面、AC 全 N曲 n譜面、共通 N曲 n譜面" */
  function counts(rows) {
    var infSongs = {}, acSongs = {}, ic = 0, ac = 0, bc = 0;
    rows.forEach(function (r) {
      var i = onInf(r);
      if (i) { infSongs[r.songKey] = 1; ic++; }
      if (r.inAc) { acSongs[r.songKey] = 1; ac++; }
      if (i && r.inAc) { bc++; }
    });
    var bs = Object.keys(infSongs).filter(function (k) { return acSongs[k]; }).length;
    return 'INF 全 ' + RSM.n0(Object.keys(infSongs).length) + '曲 ' + RSM.n0(ic) + '譜面　AC 全 ' + RSM.n0(Object.keys(acSongs).length) + '曲 ' + RSM.n0(ac)
      + '譜面　共通 ' + RSM.n0(bs) + '曲 ' + RSM.n0(bc) + '譜面';
  }

  /* Chart scopes like the score list's: key, caption, tooltip */
  function scopes(side) {
    var list = [['all', '全譜面', 'すべての譜面'],
      ['top', '最上位譜面', '曲ごとにいちばん上の譜面だけ（INF・AC のどちらかにある譜面のうち、LEGGENDARIA があれば LEGGENDARIA、無ければ ANOTHER …）'],
      ['djp', 'DJP対象譜面', '曲ごとに、INF で今いちばん DJ POINT が高い譜面だけ。INF でプレーしていない曲は出ません']];
    'BNHAL'.split('').forEach(function (t, i) {
      if (side === 'DP' && t === 'B') { return; } /* DP has no BEGINNER */
      list.push([String(i), side + t, RSM.chartTypes[i] + ' だけ']);
    });
    return list;
  }
  function inScope(data, r) {
    var s = state.scope;
    return s === 'all' ? true : s === 'top' ? r.typeIdx === data.topType[r.songKey] : s === 'djp' ? !!r.best : r.typeIdx === Number(s);
  }
  function scopeLabel() {
    if (state.scope === 'all') { return ''; }
    var s = scopes(state.side).filter(function (x) { return x[0] === state.scope; })[0];
    return s ? '［' + s[1] + '］' : '';
  }

  /* "片方が NO PLAY の譜面を除く": a chart on a side must be played there (INF LOCKED / NOT DISPLAYED = NO PLAY) */
  function played(r) { return !state.played || ((!onInf(r) || r.infRank > 0) && (!r.inAc || r.acRank > 0)); }

  /* Wins / losses / draws of INF against AC over the charts on both sides (whatever the preset); EX only where both have a score */
  function record(rows, short) {
    var l = [0, 0, 0], e = [0, 0, 0];
    rows.forEach(function (r) {
      if (!onInf(r) || !r.inAc) { return; }
      var i = r.infRank || 0, a = r.acRank || 0;
      if (!state.played || (i > 0 && a > 0)) { l[i > a ? 0 : i < a ? 1 : 2]++; }
      if (r.ex > 0 && r.acEx > 0) { e[r.ex > r.acEx ? 0 : r.ex < r.acEx ? 1 : 2]++; }
    });
    function t(x) { return RSM.n0(x[0]) + '勝' + (short ? '' : ' ') + RSM.n0(x[1]) + '敗' + (short ? '' : ' ') + RSM.n0(x[2]) + '分'; }
    return short ? 'ランプ ' + t(l) + '　' + RSM.EX + ' ' + t(e) : 'クリアランプ ' + t(l) + '　EXスコア ' + t(e);
  }

  function compare(r) {
    var inf = onInf(r);
    if (inf && !r.inAc) { return 'INFのみ'; }
    if (!inf && r.inAc) { return 'ACのみ'; }
    if (!inf) { return ''; }
    if (r.infRank > r.acRank) { return 'INF▲'; }
    if (r.acRank > r.infRank) { return 'AC▲'; }
    return r.infRank > 0 ? '=' : '';
  }
  var COMPARE_KEY = { 'INF▲': 0, '=': 1, 'AC▲': 2, '': 3, 'INFのみ': 4, 'ACのみ': 5 };
  function exGap(r) { return r.ex > 0 && r.acEx > 0 ? r.ex - r.acEx : null; }
  function lvDiff(r) { return r.inInf && r.inAc && r.level !== r.acLevel; }
  function num(v) { return v == null ? '' : v; }

  /* The chart of a row for the song columns: the INFINITAS chart, or (an arcade-only chart of a song INFINITAS has) one of the song's */
  function chartOf(r) { return r.i != null ? RSM.charts[r.i] : songs[r.songKey] || null; }
  var SONG = RSM.songCols(chartOf);
  SONG.rate = RSM.songCols(function (r) { return r.i != null ? RSM.charts[r.i] : null; }).rate;
  function infMaxMinus(r) { return RSM.maxMinus({ dl: r.dl, ex: r.ex, notes: r.notes }); }
  function acMaxMinus(r) { return RSM.maxMinus({ dl: r.acDl, ex: r.acEx, notes: r.notes }); }
  /* Lv: INF's (AC's for arcade-only charts), with AC's when it differs: 4（AC 5） */
  function levelHtml(r) {
    if (!r.inInf) { return num(r.acLevel); }
    return r.inAc && r.acLevel != null && r.acLevel !== r.level ? r.level + '<span class="note">（AC ' + r.acLevel + '）</span>' : r.level;
  }
  /* A phone: shorter headings (two lines) */
  function narrowH(wide, narrow) { return '<span class="wide-only">' + esc(wide) + '</span><span class="narrow-only">' + narrow + '</span>'; }
  function chartTd(r) { return RSM.chartClass(r.type.charAt(0)); }
  function col(id, narrow, c) { c.id = id; c.h = narrow ? narrowH(id, narrow) : esc(id); return c; }
  /* The client's AC比較 columns (ids, order): INF and AC as marks (the lamp, DJ LEVEL, EX; AC with the gap to INF) */
  var COLS = [
    col('曲名', null, { cls: 'title', key: function (r) { return r.title.toLowerCase(); }, html: function (r) { return '<span title="' + esc(r.title) + '">' + esc(r.title) + '</span>'; },
      td: function (r) { return r.type.charAt(0) === 'L' ? 'ct-L' : ''; } }),
    SONG.artist, SONG.bpm, SONG.series,
    col('譜面', '譜', { key: function (r) { return r.typeIdx; }, html: function (r) { return RSM.typeText(r.type, 'ac'); }, td: chartTd }),
    col('Lv', null, { cls: 'r', key: function (r) { var v = r.inInf ? r.level : r.acLevel; return v == null ? -1 : v; }, html: levelHtml, td: chartTd }),
    col('INF Lv', 'INF<br>Lv', { cls: 'r', key: function (r) { return r.inInf ? r.level : -1; }, html: function (r) { return r.inInf ? r.level : ''; }, td: chartTd }),
    col('INF', null, { cls: 'r', td: function () { return 'sc-col'; }, key: function (r) { return r.inInf ? r.ex == null ? -1 : r.ex : -2; },
      html: function (r) { return r.inInf ? RSM.scoreCell(r.cm, r.dl, infMaxMinus(r), r.ex) : ''; } }),
    col('INF クリアマーク', 'INF<br>クリア', { key: function (r) { return r.inInf ? RSM.clearMarks.indexOf(r.cm) : -1; }, html: function (r) { return r.inInf ? RSM.markHtml(r.cm) : ''; },
      td: function (r) { return r.inInf ? RSM.markClass(r.cm) : ''; } }),
    col('INF DJ LV', 'INF<br>DJ', { key: function (r) { return r.inInf ? RSM.djLevels.indexOf(r.dl) : -1; }, html: function (r) { return r.inInf ? RSM.djHtml(r.dl) : ''; } }),
    col('INF EXSc', 'INF<br>EXSc', { cls: 'r', key: function (r) { return r.ex == null ? -1 : r.ex; }, html: function (r) { return r.ex > 0 ? r.ex : ''; } }),
    col('INF ミス', 'INF<br>ミス', { cls: 'r', key: function (r) { return r.ex > 0 && r.miss != null ? r.miss : 1e9; }, html: function (r) { return r.ex > 0 ? num(r.miss == null ? '-' : r.miss) : ''; } }),
    col('比較', null, { cls: 'c', key: function (r) { return COMPARE_KEY[compare(r)]; }, html: function (r) { return compare(r); },
      td: function (r) { var c = compare(r); return c === 'INF▲' ? 'cmp-inf' : c === 'AC▲' ? 'cmp-ac' : 'cmp'; } }),
    col('AC', null, { td: function () { return 'sc-col'; }, key: function (r) { return r.inAc ? r.acEx == null ? -1 : r.acEx : -2; },
      html: function (r) { return r.inAc ? RSM.scoreCell(r.acCm, r.acDl, acMaxMinus(r), r.acEx, exGap(r)) : ''; } }),
    col('AC クリアマーク', 'AC<br>クリア', { key: function (r) { return r.acRank == null ? -1 : r.acRank; }, html: function (r) { return r.acCm ? RSM.markHtml(r.acCm) : ''; },
      td: function (r) { return r.inAc ? RSM.markClass(r.acCm) : ''; } }),
    col('AC DJ LV', 'AC<br>DJ', { key: function (r) { return r.acDl == null ? -1 : RSM.djLevels.indexOf(r.acDl); }, html: function (r) { return r.acDl ? RSM.wn(r.acDl, RSM.shortMark(r.acDl)) : ''; } }),
    col('AC EXSc', 'AC<br>EXSc', { cls: 'r', key: function (r) { return r.acEx == null ? -1 : r.acEx; }, html: function (r) { return num(r.acEx); } }),
    col('AC ミス', 'AC<br>ミス', { cls: 'r', key: function (r) { return r.acEx > 0 && r.acMiss != null ? r.acMiss : 1e9; }, html: function (r) { return r.acEx > 0 ? num(r.acMiss == null ? '-' : r.acMiss) : ''; } }),
    col('AC Lv', 'AC<br>Lv', { cls: 'r', key: function (r) { return r.acLevel == null ? -1 : r.acLevel; }, html: function (r) { return num(r.acLevel); }, td: chartTd }),
    col('EXSc差（INF−AC）', 'EXSc差', { cls: 'r', key: function (r) { var g = exGap(r); return g == null ? -1e9 : g; },
      html: function (r) { var g = exGap(r); return g == null ? '' : g > 0 ? '+' + g : String(g); } }),
    col('Lv違い', 'Lv≠', { cls: 'c', key: function (r) { return lvDiff(r) ? 0 : 1; }, html: function (r) { return lvDiff(r) ? '≠' : ''; } }),
    col('AC の曲名', null, { key: function (r) { return r.acTitle || ''; }, html: function (r) { return esc(r.acTitle || ''); } }),
    col('照合', null, { key: function (r) { return r.match || ''; }, html: function (r) { return MATCH_JA[r.match] || ''; } }),
    SONG.rate
  ];
  function rowClass(r) { return r.inInf && r.infHidden ? (r.cm === 'NOT DISPLAYED' ? 'dim nd-row' : 'dim') : ''; }
  /* Shorter headings of a PC where the values are short (the ids stay) */
  COLS.forEach(function (c) {
    if (c.id === 'EXSc差（INF−AC）') { c.h = 'EXSc差'; }
  });
  /* 表示設定 as the client's (ids, required, off at first). A phone shows at first the song, the chart, Lv, INF, the comparison and AC */
  var SET = RSM.colSet('ac', 'AC比較', {
    table: $('ac-list'),
    ids: function () { return COLS.map(RSM.colId); },
    required: ['曲名', '譜面', 'INF', 'AC'],
    off: ['INF Lv', 'AC Lv', 'Lv違い', 'INF クリアマーク', 'INF DJ LV', 'INF EXSc', 'AC クリアマーク', 'AC DJ LV', 'AC EXSc', 'EXSc差（INF−AC）',
      'アーティスト', 'BPM', '登場作品', 'クリアレート', 'AC の曲名', '照合'],
    phone: ['曲名', '譜面', 'Lv', 'INF', '比較', 'AC'],
    options: [RSM.shortTypeOption('ac'), RSM.markOption],
    onChange: function () { if (!$('tab-ac').hidden) { render(); } }
  });

  /* Lamp table: INF clear mark (rows) × AC clear mark (columns) */
  var INF_MARKS = ['PERFECT CLEAR', 'FULLCOMBO CLEAR', 'EXHARD CLEAR', 'HARD CLEAR', 'CLEAR', 'EASY CLEAR', 'ASSIST CLEAR', 'FAILED', 'NO PLAY'];
  var AC_MARKS = ['FULLCOMBO CLEAR', 'EXHARD CLEAR', 'HARD CLEAR', 'CLEAR', 'EASY CLEAR', 'ASSIST CLEAR', 'FAILED', 'NO PLAY'];
  var HIDDEN = '未解禁・非表示', NOT_INF = 'INF に無い', NOT_AC = 'AC に無い', TOTAL = '合計';
  function rank(label) { return label === HIDDEN ? 0 : label === 'NO PLAY' ? 0 : MARK_RANK[label]; }
  function infLabel(r) { return !r.inInf || (r.infHidden && !state.hidden) ? NOT_INF : r.infHidden ? HIDDEN : r.cm; }
  function acLabel(r) { return r.inAc ? r.acCm : NOT_AC; }

  /* The lamp table's labels on a phone: FC, EXH ...; 未解禁等, INF無, AC無, 計 */
  var CROSS_SHORT = {}; CROSS_SHORT[HIDDEN] = '未解禁等'; CROSS_SHORT[NOT_INF] = 'INF無'; CROSS_SHORT[NOT_AC] = 'AC無'; CROSS_SHORT[TOTAL] = '計';
  function crossName(l) { return RSM.wn(l, CROSS_SHORT[l] || RSM.shortMark(l)); }
  var crossCells = null;
  function renderCross(rows) {
    var cells = {};
    rows.forEach(function (r) { var k = infLabel(r) + '\t' + acLabel(r); (cells[k] = cells[k] || []).push(r); });
    var rowLabels = INF_MARKS.concat([HIDDEN, NOT_INF]).filter(function (l) {
      return INF_MARKS.indexOf(l) >= 0 || Object.keys(cells).some(function (k) { return k.split('\t')[0] === l; });
    });
    var colLabels = AC_MARKS.concat([NOT_AC]);
    function pick(rl, cl) {
      var list = [];
      Object.keys(cells).forEach(function (k) {
        var p = k.split('\t');
        if ((rl === TOTAL || p[0] === rl) && (cl === TOTAL || p[1] === cl)) { list = list.concat(cells[k]); }
      });
      return list;
    }
    crossCells = pick;
    var h = '<thead><tr><th>' + RSM.wn('INF ＼ AC', 'INF＼AC') + '</th>' + colLabels.concat([TOTAL]).map(function (c) { return '<th>' + crossName(c) + '</th>'; }).join('') + '</tr></thead><tbody>';
    rowLabels.concat([TOTAL]).forEach(function (rl) {
      h += '<tr' + (rl === TOTAL ? ' class="total"' : '') + '><td>' + crossName(rl) + '</td>';
      colLabels.concat([TOTAL]).forEach(function (cl) {
        var n = pick(rl, cl).length, cls = 'num';
        var ir = rank(rl), ar = rank(cl);
        if (ir != null && ar != null) { cls += ir > ar ? ' x-inf' : ir < ar ? ' x-ac' : ' x-same'; }
        if (cl === TOTAL) { cls += ' total'; }
        h += '<td class="' + cls + '" data-r="' + esc(rl) + '" data-c="' + esc(cl) + '">' + RSM.n0(n) + '</td>';
      });
      h += '</tr>';
    });
    $('ac-cross').innerHTML = h + '</tbody>';
  }
  $('ac-cross').addEventListener('click', function (e) {
    var td = e.target.closest('td.num');
    if (td && crossCells) { openCell(td.dataset.r, td.dataset.c); }
  });
  /* A cell in the address (cell=HC.EX: INF's label, then AC's): the clear marks' short names, HID 未解禁・非表示, NOINF INF に無い,
     NOAC AC に無い, ALL 合計 */
  var CELL_CODES = { 'PERFECT CLEAR': 'PFC', 'FULLCOMBO CLEAR': 'FC', 'EXHARD CLEAR': 'EX', 'HARD CLEAR': 'HC', 'CLEAR': 'CL', 'EASY CLEAR': 'EC',
    'ASSIST CLEAR': 'AC', 'FAILED': 'F', 'NO PLAY': 'NP' };
  CELL_CODES[HIDDEN] = 'HID'; CELL_CODES[NOT_INF] = 'NOINF'; CELL_CODES[NOT_AC] = 'NOAC'; CELL_CODES[TOTAL] = 'ALL';
  function cellLabel(code) { return Object.keys(CELL_CODES).filter(function (l) { return CELL_CODES[l] === code; })[0] || null; }
  /* The charts of a cell in the window, with a link to it (the address with the cell) */
  function openCell(rl, cl) {
    var rows = crossCells(rl, cl);
    if (!rows.length) { return; }
    RSM.showCharts(state.side + ' INF ' + rl + ' × AC ' + cl, rows, SET.shown(COLS), rowClass,
      location.hash.slice(1) + '/cell=' + CELL_CODES[rl] + '.' + CELL_CODES[cl]);
  }

  function defaultFolder() {
    var g = RSM.groups[0];
    if (!g) { return ''; }
    state.open[g.id] = true;
    return g.folders.length ? 'f' + g.folders[g.folders.length - 1].id : 'g' + g.id;
  }

  function fillVersions() {
    $('ac-ver').innerHTML = A.versions.map(function (v) {
      return '<option value="' + v.no + '">' + esc(v.name) + '（' + Object.keys(v.files).join('・') + '）</option>';
    }).join('');
    $('ac-preset').innerHTML = PRESETS.map(function (p, i) { return '<option value="' + i + '">' + esc(p.name) + '</option>'; }).join('');
  }

  function showEmpty(text) {
    $('ac-tree').innerHTML = '';
    $('ac-list').tHead.innerHTML = '';
    $('ac-list').tBodies[0].innerHTML = '';
    $('ac-cross').innerHTML = '';
    $('ac-empty').hidden = false;
    $('ac-empty').textContent = text;
    $('ac-side-summary').textContent = '';
    $('ac-record').textContent = '';
    $('ac-record-short').textContent = '';
    $('ac-summary').textContent = '';
  }

  /* Loads data/ac-NN.js once (a script tag, so it also works from file://) */
  var loading = {};
  function load(v, done) {
    if (window.RSM_AC_DATA[v.no]) { done(); return; }
    if (loading[v.no]) { return; }
    loading[v.no] = true;
    var s = document.createElement('script');
    s.src = v.file;
    s.onload = function () { loading[v.no] = false; done(); };
    s.onerror = function () { loading[v.no] = false; showEmpty(v.name + ' のデータ（' + v.file + '）を読み込めませんでした。'); };
    document.body.appendChild(s);
  }

  function render() {
    RSM.seg($('ac-side'), state.side, function (v) { state.side = v; if (v === 'DP' && state.scope === '0') { state.scope = 'all'; } render(); });
    var SHORT_SCOPES = { all: '全部', top: '最上位', djp: 'DJP' };
    $('ac-scope').innerHTML = scopes(state.side).map(function (s) {
      return '<button type="button" data-v="' + s[0] + '" title="' + s[2] + '">' + RSM.wn(s[1], SHORT_SCOPES[s[0]] || s[1].charAt(2)) + '</button>';
    }).join('');
    $('ac-more').classList.toggle('changed', !state.played || state.hidden);
    $('ac-find').classList.toggle('changed', !!$('ac-search').value.trim());
    RSM.seg($('ac-scope'), state.scope, function (v) { state.scope = v; render(); });
    RSM.seg($('ac-view'), state.view, function (v) { state.view = v; render(); });
    var v = version(state.ver);
    /* The chart scope (SPA, top, djp; all left out) and the filter (its key; all left out) after the folder */
    var scopeName = state.scope === 'all' ? '' : state.scope === 'top' || state.scope === 'djp' ? state.scope
      : (scopes(state.side).filter(function (x) { return x[0] === state.scope; })[0] || [])[1] || '';
    var presetKey = state.preset ? PRESETS[state.preset].key : '';
    RSM.setHash(['ac', state.ver, state.side, state.view, state.sel].concat(presetKey ? [scopeName || 'all', presetKey] : [scopeName], [optsPart()]));
    $('ac-played').checked = state.played;
    $('ac-hidden').checked = state.hidden;
    /* A link's cell: opened once the lamp table is drawn (after the version's data is loaded) */
    var cell = state.cell;
    if (!v) { state.cell = null; showEmpty('AC のスコアはありません（クライアントの「AC比較」タブで CSV を取り込むと、ここに出ます）。'); return; }
    $('ac-ver').value = String(v.no);
    var file = v.files[state.side];
    $('ac-info').textContent = Object.keys(v.files).map(function (s) {
      var f = v.files[s];
      return s + ': ' + RSM.n0(f.songs) + '曲・最終プレー ' + (f.newestPlay || '-');
    }).join('　');
    if (!file) { state.cell = null; showEmpty(v.name + ' の ' + state.side + ' の CSV は取り込まれていません。'); return; }
    if (!window.RSM_AC_DATA[v.no]) { showEmpty('読み込み中…'); load(v, render); return; }
    state.cell = null;
    var data = rowsOf(v.no, state.side), preset = PRESETS[state.preset];
    var scoped = function (r) { return inScope(data, r); };
    var pass = function (r) { return scoped(r) && preset.f(r, onInf(r)) && played(r); };
    var sideRows = data.rows.filter(scoped), sl = scopeLabel();
    $('ac-side-summary').textContent = state.side + ' 全体' + sl + '（INF と AC ' + v.name + '）　' + counts(sideRows);
    RSM.folderTree($('ac-tree'), state.side, state, function (k) { state.sel = k; if (phone.matches) { setFolders(false); } render(); }, function (f) {
      return folderRows(data, 'f' + f.id).filter(pass).length;
    });
    var all = state.sel ? folderRows(data, state.sel).filter(scoped) : [];
    var text = $('ac-search').value.trim().toLowerCase();
    var rows = all.filter(pass).filter(function (r) {
      return !text || r.title.toLowerCase().indexOf(text) >= 0 || (r.acTitle || '').toLowerCase().indexOf(text) >= 0;
    });
    var list = state.view === 'list';
    $('ac-list').hidden = !list;
    $('ac-cross').hidden = list;
    $('ac-cross-note').hidden = list;
    if (list) {
      /* The sort stays on its column when the columns are reordered (a phone) */
      var cols = SET.shown(COLS);
      var byTitle = state.sortId == null || RSM.colIndex(cols, state.sortId) < 0;
      RSM.table($('ac-list'), cols, byTitle ? rows.slice().sort(RSM.byTitle) : rows, state, render, rowClass);
    } else {
      renderCross(rows);
    }
    if (cell && !list) {
      var p = cell.split('.'), rl = cellLabel(p[0]), cl = cellLabel(p[1]);
      if (rl && cl) { openCell(rl, cl); }
    }
    $('ac-empty').hidden = rows.length > 0 || !list;
    $('ac-empty').textContent = state.sel ? '該当する譜面はありません。' : '左のフォルダを選択してください。';
    $('ac-record').textContent = 'INF の AC に対する勝敗　' + state.side + ' 全体' + sl + '　' + record(sideRows)
      + (state.sel ? '　｜　' + RSM.folderLabel(state.sel) + sl + '　' + record(all) : '');
    /* A phone: the chosen folder's only (the side's whole under ⚙) */
    $('ac-record-short').textContent = 'INF 対 AC' + (state.sel ? '（' + folderShort(state.sel) + '）' : '（' + state.side + ' 全体）') + '　' + record(state.sel ? all : sideRows, true);
    var f = state.sel && RSM.findFolder(state.sel);
    $('ac-folders').innerHTML = '📁 ' + (!state.sel ? 'フォルダを選ぶ' : f && f.folder ? esc(f.group.name) + ' / ' + RSM.wn(f.folder.name, RSM.shortMark(f.folder.name))
      : esc(RSM.folderLabel(state.sel))) + (state.sel ? '（' + RSM.n0(rows.length) + '）' : '') + ' <span class="tw">' + (foldersOpen ? '▲' : '▼') + '</span>';
    $('ac-summary').textContent = state.sel
      ? RSM.folderLabel(state.sel) + sl + '　' + counts(all) + '　｜　表示（' + preset.name + (text ? '・「' + text + '」' : '') + '）: ' + RSM.n0(rows.length) + ' 譜面'
      : '';
  }

  fillVersions();
  $('ac-ver').addEventListener('change', function () { state.ver = Number(this.value); render(); });
  $('ac-preset').addEventListener('change', function () { state.preset = Number(this.value); render(); });
  $('ac-played').addEventListener('change', function () { state.played = this.checked; render(); });
  $('ac-hidden').addEventListener('change', function () { state.hidden = this.checked; render(); });
  $('ac-search').addEventListener('input', render);
  /* The two checks in the address, as the last part "o=" + flags joined by "." (left out when both are the defaults):
     np 片方が NO PLAY の譜面も数える (片方が NO PLAY の譜面を除く off), hd INF の未解禁・非表示も数える */
  function optsPart() {
    var f = [];
    if (!state.played) { f.push('np'); }
    if (state.hidden) { f.push('hd'); }
    return f.length ? 'o=' + f.join('.') : '';
  }
  function folderShort(key) { var f = RSM.findFolder(key); return !f ? '' : f.folder ? RSM.shortMark(f.folder.name) : f.group.name; }

  /* A phone: the checks and the counts under ⚙, the search box under 🔍, the folder tree under the folder's button */
  $('ac-more').addEventListener('click', function () { $('tab-ac').classList.toggle('more-open'); });
  $('ac-find').addEventListener('click', function () {
    var on = !$('tab-ac').classList.contains('finding');
    $('tab-ac').classList.toggle('finding', on);
    if (on) { $('ac-search').focus(); }
  });
  var FOLDERS_KEY = 'rsm.acFolders';
  var foldersOpen = (function () { try { return RSM.load(FOLDERS_KEY) === '1'; } catch (e) { return false; } })();
  function setFolders(open) {
    foldersOpen = open;
    $('tab-ac').classList.toggle('folders-open', open);
    $('ac-folders').setAttribute('aria-expanded', open ? 'true' : 'false');
    try { RSM.save(FOLDERS_KEY, open ? '1' : '0'); } catch (e) { /* only for this visit */ }
  }
  setFolders(foldersOpen);
  $('ac-folders').addEventListener('click', function () { setFolders(!foldersOpen); render(); });
  function onPhoneChange() { if (!$('tab-ac').hidden) { render(); } }
  if (phone.addEventListener) { phone.addEventListener('change', onPhoneChange); } else if (phone.addListener) { phone.addListener(onPhoneChange); }

  /* #ac/33/SP/list/f12, #ac/33/SP/cross/f12/SPA/ac-better/o=np/cell=HC.EX */
  RSM.tabs.ac = {
    show: function (args) {
      /* The checks (o=np.hd) and a cell of the lamp table (cell=HC.EX) at the end */
      var opts = args.filter(function (a) { return /^o=/.test(a); })[0], cell = args.filter(function (a) { return /^cell=/.test(a); })[0];
      args = args.filter(function (a) { return !/^(o|cell)=/.test(a); });
      var no = Number(args[0]);
      if (version(no)) { state.ver = no; }
      if (RSM.playSides.indexOf(args[1]) >= 0) { state.side = args[1]; }
      if (RSM.playSides.indexOf(state.side) < 0) { state.side = RSM.playSides[0]; }
      state.cell = cell ? cell.slice(5) : null;
      if (args[2] === 'list' || args[2] === 'cross') { state.view = args[2]; }
      var f = args[3] && RSM.findFolder(args[3]);
      state.sel = f ? args[3] : state.sel || defaultFolder();
      if (f) { state.open[f.group.id] = true; }
      /* The chart scope and the filter: only with an address that has the version (the tab's button keeps the ones set) */
      if (args[0]) {
        var sc = args[4] || 'all';
        var found = scopes(state.side).filter(function (x) { return x[0] === sc || x[1] === sc; })[0];
        state.scope = found ? found[0] : 'all';
        var p = PRESETS.map(function (x) { return x.key; }).indexOf(args[5] || 'all');
        state.preset = p >= 0 ? p : 0;
        $('ac-preset').value = String(state.preset);
        var f2 = (opts || '').replace(/^o=/, '').split('.');
        state.played = f2.indexOf('np') < 0;
        state.hidden = f2.indexOf('hd') >= 0;
      }
      render();
    }
  };
})();
