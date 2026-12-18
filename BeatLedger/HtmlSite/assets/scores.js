/* 曲スコア一覧 tab: the folder tree of a play side on the left, the charts of the selected folder on the right (my scores only).
   Like the client: the chart scope (all / each song's highest / one difficulty), 全曲 on top, and the folder lamps
   (the lowest clear lamp and DJ LEVEL of the folder's charts in the scope, LOCKED / NOT DISPLAYED aside) */
(function () {
  'use strict';
  var RSM = window.RSM, $ = RSM.$;
  var COLS = ['title', 'artist', 'bpm', 'series', 'type', 'level', 'rate', 'mark', 'djLevel', 'ex', 'djpm', 'count', 'pg', 'gr', 'miss', 'bad', 'poor', 'djp', 'sdjp']
    .map(function (k) { return RSM.col[k]; });
  /* A phone: the song, the chart, the clear mark, DJ LEVEL and EX on the left; the artist, BPM and series at the right end */
  var phone = window.matchMedia('(max-width: 760px)');
  var PHONE_COLS = ['title', 'type', 'level', 'mark', 'djLevel', 'ex', 'djpm', 'miss', 'count', 'rate', 'djp', 'sdjp', 'pg', 'gr', 'bad', 'poor', 'artist', 'bpm', 'series']
    .map(function (k) { return RSM.col[k]; });
  /* DOUBLE BATTLE: no clear rate or DJ POINT */
  var DB_COLS = COLS.filter(function (c) { return [RSM.col.rate, RSM.col.djp, RSM.col.sdjp].indexOf(c) < 0; });
  /* The prefix of the difficulty scopes: SP / DP, DB for the DOUBLE BATTLE categories */
  function prefix(side) { return RSM.isDb(side) ? 'DB' : side; }
  var state = { side: 'SP', scope: 'all', sel: '', open: {}, sort: -1, desc: false };

  /* The folder lamp options, remembered by the viewer's browser */
  var DJ_KEY = 'rsm.folderDjLevel', ANIM_KEY = 'rsm.folderLampAnimation';
  function load(key) { try { return localStorage.getItem(key) !== '0'; } catch (e) { return true; } }
  function save(key, on) { try { localStorage.setItem(key, on ? '1' : '0'); } catch (e) { /* only for this visit */ } }
  var showDj = load(DJ_KEY), animate = load(ANIM_KEY);

  /* Chart scopes of a side: key, caption, tooltip, caption on a phone */
  function scopes(side) {
    var list = [['all', '全譜面', 'すべての譜面', '全部'],
      ['top', '最上位譜面', '曲ごとにいちばん上の譜面だけ（LEGGENDARIA があれば LEGGENDARIA、無ければ ANOTHER …）', '最上位']];
    if (!RSM.isDb(side)) { list.push(['djp', 'DJP対象譜面', '曲ごとに、今いちばん DJ POINT が高い譜面だけ（DJ POINT の列の * の譜面）。プレーしていない曲は出ません', 'DJP']); }
    'BNHAL'.split('').forEach(function (t, i) {
      if (side === 'DP' && t === 'B') { return; } /* DP has no BEGINNER */
      list.push([prefix(side) + t, prefix(side) + t, RSM.chartTypes[i] + ' だけ', t]);
    });
    return list;
  }

  /* Each song's highest chart type per side */
  var topType = {};
  RSM.charts.forEach(function (r) {
    var k = r.songId + r.side;
    if (topType[k] == null || r.typeIdx > topType[k]) { topType[k] = r.typeIdx; }
  });
  function inScope(r) {
    return state.scope === 'all' ? true : state.scope === 'top' ? r.typeIdx === topType[r.songId + r.side]
      : state.scope === 'djp' ? r.best : r.diff === state.scope;
  }

  /* Folder lamp: lowest rank of the charts (clear lamp 0 NO PLAY .. 7 FULL COMBO, DJ LEVEL 0 NO PLAY, 1 F .. 8 AAA, 9 MAX-, 10 MAX) */
  var LAMP_RANK = { 'FAILED': 1, 'ASSIST CLEAR': 2, 'EASY CLEAR': 3, 'CLEAR': 4, 'HARD CLEAR': 5, 'EXHARD CLEAR': 6, 'FULLCOMBO CLEAR': 7, 'PERFECT CLEAR': 7 };
  var DJ_RANK = { 'F': 1, 'E': 2, 'D': 3, 'C': 4, 'B': 5, 'A': 6, 'AA': 7, 'AAA': 8, 'MAX': 10 };
  var LAMP_NAMES = ['NO PLAY', 'FAILED', 'ASSIST CLEAR', 'EASY CLEAR', 'CLEAR', 'HARD CLEAR', 'EXHARD CLEAR', 'FULLCOMBO CLEAR'];
  var DJ_NAMES = ['NO PLAY', 'F', 'E', 'D', 'C', 'B', 'A', 'AA', 'AAA', 'AAA', 'MAX'];
  function lampOf(charts) {
    var lamp = null, dj = null;
    charts.forEach(function (r) {
      if (!RSM.unlocked(r)) { return; }
      var l = LAMP_RANK[r.cm] || 0, d = r.dl === 'AAA' && RSM.maxMinus(r) ? 9 : DJ_RANK[r.dl] || 0;
      lamp = lamp == null ? l : Math.min(lamp, l);
      dj = dj == null ? d : Math.min(dj, d);
    });
    return { lamp: lamp || 0, dj: showDj ? dj || 0 : 0, counted: lamp != null };
  }
  /* The lamp area before a folder's name (always, to keep the names in line); for 全曲 only when lit */
  function lampHtml(charts, onlyLit) {
    var v = lampOf(charts);
    if (onlyLit && !v.lamp && !v.dj) { return ''; }
    var tip = v.counted ? 'フォルダランプ: ' + LAMP_NAMES[v.lamp] + '　DJ LEVEL: ' + (v.dj === 9 ? 'AAA（MAX-）' : DJ_NAMES[v.dj]) + '（未解禁・非表示の譜面を除く）'
      : 'フォルダランプ: なし（解禁済みの譜面が無い）';
    return '<span class="fl' + (showDj ? '' : ' nodj') + '" title="' + tip + '">'
      + (v.lamp ? '<i class="bar l' + v.lamp + '"></i>' : '<i class="bar"></i>')
      + (v.dj ? '<b class="d' + v.dj + '">' + DJ_NAMES[v.dj] + '</b>' : '') + '</span>';
  }

  /* The clear lamp / DJ LEVEL breakdown of the listed charts: two stacked bars, the best on the left. LOCKED / NOT DISPLAYED
     are left out unless 未解禁を含める (as the statistics). A segment's tooltip has its count and the share of it or better,
     a click lists its charts */
  var BD_OPEN_KEY = 'rsm.scoreBreakdown', BD_LOCKED_KEY = 'rsm.scoreBreakdownLocked', BD_ONEROW_KEY = 'rsm.scoreBreakdownOneRow';
  var bdLocked = (function () { try { return localStorage.getItem(BD_LOCKED_KEY) === '1'; } catch (e) { return false; } })();
  var LOCKED_MARKS = ['LOCKED', 'NOT DISPLAYED'];
  /* name, short text, fill. PERFECT counts as FC (the game keeps no PERFECT and lights the folder FC) */
  var BD_LAMPS = [
    ['FULLCOMBO CLEAR', 'FC', '#009ba5'], ['EXHARD CLEAR', 'EXH', '#ebb900'],
    ['HARD CLEAR', 'HARD', '#d72d2d'], ['CLEAR', 'CLEAR', '#1e6ee6'], ['EASY CLEAR', 'EASY', '#41a532'],
    ['ASSIST CLEAR', 'ASSIST', '#9155d7'], ['FAILED', 'FAILED', '#6e737d']];
  var BD_DJ = [
    ['MAX', 'MAX', '#e13278'], ['AAA', 'AAA', '#d7a000'], ['AA', 'AA', '#919baf'], ['A', 'A', '#288c50'], ['B', 'B', '#4678be'],
    ['C', 'C', '#6e96cd'], ['D', 'D', '#91acd7'], ['E', 'E', '#afc1e1'], ['F', 'F', '#c8d2e8']];
  function light(hex) {
    var n = parseInt(hex.slice(1), 16);
    return ((n >> 16) * 0.299 + ((n >> 8) & 255) * 0.587 + (n & 255) * 0.114) > 160;
  }
  /* Whole percents from 10 %, one decimal below; never 100 % unless it is all of them */
  function pct(n, total) {
    if (!total) { return '-'; }
    var p = n * 100 / total;
    if (p >= 10) { return (n < total ? Math.min(Math.round(p), 99) : 100) + '%'; }
    return (n ? Math.max(Math.round(p * 10) / 10, 0.1) : 0) + '%';
  }
  var bdSegs = [];
  function breakdownHtml(bar, parts, key, charts, title) {
    var total = charts.length, atLeast = 0, html = '';
    var groups = parts.map(function () { return []; }), np = [], lk = [];
    charts.forEach(function (r) {
      if (LOCKED_MARKS.indexOf(r.cm) >= 0) { lk.push(r); return; }
      var v = key(r), i = -1;
      parts.forEach(function (p, j) { if (p[0] === v) { i = j; } });
      (i >= 0 ? groups[i] : np).push(r);
    });
    function seg(name, short, rows, cls, fill, ranked, first) {
      if (!rows.length) { return; }
      atLeast += ranked ? rows.length : 0;
      /* The FC segment is "FC/PFC" when it has a PERFECT, for those who care */
      var perfect = name === 'FULLCOMBO CLEAR' ? rows.filter(function (r) { return r.cm === 'PERFECT CLEAR'; }).length : 0;
      if (perfect) { name = 'FULLCOMBO / PERFECT CLEAR'; short = 'FC/PFC'; }
      var tip = bar + ': ' + name + '  ' + RSM.n0(rows.length) + ' 譜面（' + pct(rows.length, total) + '）'
        + (perfect ? '\nうち PERFECT CLEAR: ' + RSM.n0(perfect) + ' 譜面' : '')
        + (ranked && !first ? '\n' + name + ' 以上: ' + RSM.n0(atLeast) + ' 譜面（' + pct(atLeast, total) + '）' : '') + '\nクリックで譜面の一覧';
      bdSegs.push({ title: title + ' / ' + bar + ': ' + name, rows: rows });
      html += '<div class="bd-seg' + cls + '" data-i="' + (bdSegs.length - 1) + '" title="' + tip + '" style="flex:' + rows.length + ' 1 0'
        + (fill ? ';background:' + fill : '') + '"><span>' + short + ' </span>' + pct(rows.length, total) + '</div>';
    }
    var first = true;
    parts.forEach(function (p, i) {
      if (groups[i].length) { seg(p[0], p[1], groups[i], light(p[2]) ? ' light' : '', p[2], true, first); first = false; }
    });
    seg('NO PLAY', 'NO PLAY', np, ' np light', null, false);
    seg('未解禁', '未解禁', lk, ' lk light', null, false);
    return '<div class="bd-row"><span>' + RSM.wn(bar, bar === 'クリアランプ' ? 'クリア' : 'DJ LV') + '</span><div class="bd-bar">' + html + '</div></div>';
  }
  /* Hides a segment's name, then its percent, when they don't fit */
  function fitBreakdown() {
    Array.prototype.forEach.call(document.querySelectorAll('#sl-bd-bars .bd-seg'), function (s) {
      var name = s.firstChild;
      name.style.display = '';
      s.style.color = '';
      if (s.scrollWidth > s.clientWidth) { name.style.display = 'none'; }
      if (s.scrollWidth > s.clientWidth) { s.style.color = 'transparent'; }
    });
  }
  function renderBreakdown(rows, title) {
    var counted = bdLocked ? rows : rows.filter(function (r) { return LOCKED_MARKS.indexOf(r.cm) < 0; });
    var locked = rows.length - rows.filter(function (r) { return LOCKED_MARKS.indexOf(r.cm) < 0; }).length;
    bdSegs = [];
    $('sl-bd-note').innerHTML = !rows.length ? '' : bdLocked || !locked ? RSM.n0(rows.length) + ' 譜面'
      : RSM.wn(RSM.n0(rows.length - locked) + ' 譜面（未解禁 ' + RSM.n0(locked) + ' 譜面を除く）', RSM.n0(rows.length - locked) + '譜面（未解禁' + RSM.n0(locked) + '除く）');
    $('sl-bd-bars').innerHTML = !counted.length
      ? '<div class="bd-empty">' + (rows.length ? '解禁済みの譜面がありません' : '譜面がありません') + '</div>'
      : breakdownHtml('クリアランプ', BD_LAMPS, function (r) { return r.cm === 'PERFECT CLEAR' ? 'FULLCOMBO CLEAR' : r.cm; }, counted, title)
        + breakdownHtml('DJ LEVEL', BD_DJ, function (r) { return r.dl; }, counted, title);
    fitBreakdown();
  }
  (function () {
    var d = $('sl-breakdown');
    try { if (localStorage.getItem(BD_OPEN_KEY) === '0') { d.open = false; } } catch (e) { /* open */ }
    d.addEventListener('toggle', function () {
      try { localStorage.setItem(BD_OPEN_KEY, d.open ? '1' : '0'); } catch (e) { /* only for this visit */ }
      if (d.open) { fitBreakdown(); }
    });
    /* 1段で表示: the two bars side by side */
    var oneRow = (function () { try { return localStorage.getItem(BD_ONEROW_KEY) === '1'; } catch (e) { return false; } })();
    d.classList.toggle('onerow', oneRow);
    $('sl-bd-onerow').checked = oneRow;
    $('sl-bd-onerow').addEventListener('change', function () {
      d.classList.toggle('onerow', this.checked);
      try { localStorage.setItem(BD_ONEROW_KEY, this.checked ? '1' : '0'); } catch (e) { /* only for this visit */ }
      fitBreakdown();
    });
    $('sl-bd-locked').checked = bdLocked;
    $('sl-bd-locked').addEventListener('change', function () {
      bdLocked = this.checked;
      try { localStorage.setItem(BD_LOCKED_KEY, bdLocked ? '1' : '0'); } catch (e) { /* only for this visit */ }
      render();
    });
    $('sl-bd-bars').addEventListener('click', function (e) {
      var s = e.target.closest('.bd-seg');
      if (s && bdSegs[+s.dataset.i]) { RSM.showCharts(bdSegs[+s.dataset.i].title, bdSegs[+s.dataset.i].rows); }
    });
    window.addEventListener('resize', fitBreakdown);
  })();

  /* The DJ POINT total of the listed charts, and of those that count for their songs' DJ POINT (the * charts) when that
     differs; empty for DOUBLE BATTLE and charts without a DJ POINT */
  function djPointText(rows) {
    var all = 0, best = 0, any = false, same = true;
    rows.forEach(function (r) {
      if (r.djp == null) { return; }
      any = true;
      all += r.djp;
      if (r.best) { best += r.djp; } else { same = false; }
    });
    function f(v) { return v.toLocaleString('ja-JP', { minimumFractionDigits: 2, maximumFractionDigits: 2 }); }
    return any ? '　DJ POINT 合計 ' + f(all) + (same ? '' : '（DJP対象譜面 ' + f(best) + '）') : '';
  }

  function scopeCharts(key) {
    var list = key === 'all' ? RSM.sideCharts(state.side) : RSM.chartsOf(key, state.side);
    return state.scope === 'all' ? list : list.filter(inScope);
  }

  /* First view: the last folder of the first group (the highest level) */
  function defaultFolder() {
    var g = RSM.groups[0];
    if (!g) { return ''; }
    state.open[g.id] = true;
    return g.folders.length ? 'f' + g.folders[g.folders.length - 1].id : 'g' + g.id;
  }

  function scopeLabel() {
    var s = scopes(state.side).filter(function (x) { return x[0] === state.scope; })[0];
    return s ? s[1] : '';
  }

  function render() {
    if (RSM.sides().indexOf(state.side) < 0) { state.side = 'SP'; }
    RSM.sideButtons($('sl-side'));
    RSM.seg($('sl-side'), state.side, function (v) {
      /* SPA → DPA / DBA; DP has no BEGINNER, DB no DJP対象 */
      if (state.scope.length === 3) { state.scope = prefix(v) + state.scope.charAt(2); }
      if (state.scope === 'DPB' || (state.scope === 'djp' && RSM.isDb(v))) { state.scope = 'all'; }
      state.side = v;
      render();
    });
    $('sl-scope').innerHTML = scopes(state.side).map(function (s) {
      return '<button type="button" data-v="' + s[0] + '" title="' + s[2] + '">' + RSM.wn(s[1], s[3]) + '</button>';
    }).join('');
    RSM.seg($('sl-scope'), state.scope, function (v) { state.scope = v; render(); });
    $('sl-tree').classList.toggle('still', !animate);
    RSM.folderTree($('sl-tree'), state.side, state, function (k) { state.sel = k; if (phone.matches) { setFolders(false); } render(); },
      function (f) { return scopeCharts('f' + f.id).length; },
      {
        top: { key: 'all', label: '全曲（' + scopeCharts('all').length + '）' },
        lamp: function (f) { return f ? lampHtml(scopeCharts('f' + f.id), false) : lampHtml(scopeCharts('all'), true); }
      });
    var all = state.sel ? scopeCharts(state.sel) : [];
    var text = $('sl-search').value.trim().toLowerCase();
    var rows = text ? all.filter(function (r) { return r.title.toLowerCase().indexOf(text) >= 0 || r.artist.toLowerCase().indexOf(text) >= 0; }) : all;
    if (state.sort < 0) { rows = rows.slice().sort(RSM.byTitle); }
    /* The difficulty tables' columns right of Lv, for the charts listed (not DOUBLE BATTLE); the sort stays on its column */
    var base = RSM.isDb(state.side) ? DB_COLS : COLS;
    var cols = (phone.matches ? PHONE_COLS : COLS).filter(function (c) { return base.indexOf(c) >= 0; });
    if (!RSM.isDb(state.side)) {
      /* A phone has them after EX */
      var at = cols.indexOf(phone.matches ? RSM.col.ex : RSM.col.level) + 1;
      cols = cols.slice(0, at).concat(RSM.tableCols(all), cols.slice(at));
    }
    if (state.sort >= 0) {
      state.sort = cols.map(function (c) { return c.h; }).indexOf(state.sortH);
      if (state.sort < 0) { rows = rows.slice().sort(RSM.byTitle); }
    }
    RSM.table($('sl-list'), cols, rows, state, function () { state.sortH = cols[state.sort] ? cols[state.sort].h : null; render(); }, RSM.dimRow);
    $('sl-empty').hidden = rows.length > 0;
    $('sl-empty').textContent = state.sel ? '該当する譜面はありません。' : '左のフォルダを選択してください。';
    var label = state.sel === 'all' ? '全曲' : RSM.folderLabel(state.sel);
    var f = state.sel && state.sel !== 'all' && RSM.findFolder(state.sel);
    $('sl-folders').innerHTML = '📁 ' + (!state.sel ? 'フォルダを選ぶ' : f && f.folder ? RSM.esc(f.group.name) + ' / ' + RSM.wn(f.folder.name, RSM.shortMark(f.folder.name))
      : RSM.esc(label)) + (state.sel ? '（' + all.length + '）' : '') + ' <span class="tw">' + (foldersOpen ? '▲' : '▼') + '</span>';
    $('sl-find').classList.toggle('changed', !!text);
    renderBreakdown(rows, RSM.sideName(state.side) + ' ' + label + (state.scope === 'all' ? '' : '［' + scopeLabel() + '］'));
    $('sl-summary').textContent = state.sel
      ? RSM.sideName(state.side) + ' ' + label + (state.scope === 'all' ? '' : '［' + scopeLabel() + '］') + ': ' + rows.length + ' 譜面' + djPointText(rows)
        + (text ? '（' + all.length + ' 譜面のうち「' + text + '」を含むもの）' : '')
        + (RSM.isDb(state.side) ? '　DOUBLE BATTLE（ノーツ数は SP の2倍。ゲームは保存しないので、記録したプレーから作った自己ベスト）'
          : '　DJ POINT の * は曲の DJ POINT になっている譜面')
      : '';
    RSM.setHash(['scores', state.side, state.sel, state.scope === 'all' ? '' : state.scope]);
  }

  $('sl-search').addEventListener('input', render);

  /* A phone: the folder tree (and the folder lamp options) folded under a button showing the folder, closed when a folder is picked;
     the search box under 🔍 */
  var FOLDERS_KEY = 'rsm.scoreFolders';
  var foldersOpen = (function () { try { return localStorage.getItem(FOLDERS_KEY) === '1'; } catch (e) { return false; } })();
  function setFolders(open) {
    foldersOpen = open;
    $('tab-scores').classList.toggle('folders-open', open);
    $('sl-folders').setAttribute('aria-expanded', open ? 'true' : 'false');
    try { localStorage.setItem(FOLDERS_KEY, open ? '1' : '0'); } catch (e) { /* only for this visit */ }
  }
  setFolders(foldersOpen);
  $('sl-folders').addEventListener('click', function () { setFolders(!foldersOpen); render(); });
  $('sl-find').addEventListener('click', function () {
    var on = !$('tab-scores').classList.contains('finding');
    $('tab-scores').classList.toggle('finding', on);
    if (on) { $('sl-search').focus(); }
  });
  if ($('sl-search').value) { $('tab-scores').classList.add('finding'); }
  function onPhoneChange() { if (!$('tab-scores').hidden) { render(); } }
  if (phone.addEventListener) { phone.addEventListener('change', onPhoneChange); } else if (phone.addListener) { phone.addListener(onPhoneChange); }
  $('sl-dj').checked = showDj;
  $('sl-anim').checked = animate;
  $('sl-dj').addEventListener('change', function () { showDj = this.checked; save(DJ_KEY, showDj); render(); });
  $('sl-anim').addEventListener('change', function () { animate = this.checked; save(ANIM_KEY, animate); render(); });

  /* #scores/SP/f12, #scores/SP/f12/SPA (the chart scope), #scores/DP/all/top, #scores/SP/all/djp */
  RSM.tabs.scores = {
    show: function (args) {
      if (RSM.sides().indexOf(args[0]) >= 0) { state.side = args[0]; }
      var f = args[1] && args[1] !== 'all' && RSM.findFolder(args[1]);
      state.sel = args[1] === 'all' ? 'all' : f ? args[1] : state.sel || defaultFolder();
      if (f) { state.open[f.group.id] = true; }
      var scope = args[2];
      if (scope && scopes(state.side).some(function (s) { return s[0] === scope; })) { state.scope = scope; }
      render();
    }
  };
})();
