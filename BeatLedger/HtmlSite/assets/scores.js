/* 曲スコア一覧 tab: the folder tree of a play side on the left, the charts of the selected folder on the right (my scores only).
   Like the client: the chart scope (all / each song's highest / one difficulty), 全曲 on top, and the folder lamps
   (the lowest clear lamp and DJ LEVEL of the folder's charts in the scope, LOCKED / NOT DISPLAYED aside) */
(function () {
  'use strict';
  var RSM = window.RSM, $ = RSM.$;
  var COLS = ['title', 'artist', 'bpm', 'series', 'type', 'level', 'rate', 'mark', 'djLevel', 'ex', 'djpm', 'count', 'pg', 'gr', 'miss', 'bad', 'poor', 'djp', 'sdjp']
    .map(function (k) { return RSM.col[k]; });
  var phone = window.matchMedia('(max-width: 760px)');
  /* DOUBLE BATTLE: no clear rate or DJ POINT */
  var DB_COLS = COLS.filter(function (c) { return [RSM.col.rate, RSM.col.djp, RSM.col.sdjp].indexOf(c) < 0; });
  /* The prefix of the difficulty scopes: SP / DP, DB for the DOUBLE BATTLE categories */
  function prefix(side) { return RSM.isDb(side) ? 'DB' : side; }
  var state = { side: RSM.firstSide(), scope: 'all', sel: '', open: {}, sortId: null, desc: false };

  /* The mark left of the title, as the client's: the clear lamp and the DJ LEVEL (MAX- orange), always first (not in 表示設定).
     Sorted by the lamp, then the DJ LEVEL */
  var MARK_ORDER = { 'FAILED': 1, 'ASSIST CLEAR': 2, 'EASY CLEAR': 3, 'CLEAR': 4, 'HARD CLEAR': 5, 'EXHARD CLEAR': 6, 'FULLCOMBO CLEAR': 7, 'PERFECT CLEAR': 8 };
  var MARK_COL = { id: '#mark', h: '', cls: 'mk', fixed: true,
    key: function (r) { return (MARK_ORDER[r.cm] || 0) * 100 + RSM.djLevels.indexOf(r.dl) * 2 + (RSM.maxMinus(r) ? 1 : 0); },
    html: function (r) { return RSM.lampIcon(r.cm, r.dl, RSM.maxMinus(r)); } };

  /* 表示設定: the columns as the client's (ids, required, off at first); the difficulty tables' columns right of Lv (a phone: after EX).
     A phone shows at first the song, the chart, Lv, the clear mark, DJ LEVEL and EX (and the tables) */
  function tableIds() {
    var ids = [];
    RSM.tables.forEach(function (t) { t.cols.forEach(function (c) { if (ids.indexOf(c.h) < 0) { ids.push(c.h); } }); });
    return ids;
  }
  var SET = RSM.colSet('scores', '曲スコア一覧', {
    table: $('sl-list'),
    ids: function () {
      var ids = COLS.map(RSM.colId), at = ids.indexOf('Lv') + 1;
      return ids.slice(0, at).concat(tableIds(), ids.slice(at));
    },
    required: ['曲名', '譜面', 'Lv', 'EXスコア'],
    off: ['アーティスト', 'BPM', '登場作品'],
    /* A phone has the mark: the clear mark and DJ LEVEL columns are off there at first */
    phone: ['曲名', '譜面', 'Lv', 'EXスコア'].concat(tableIds()),
    options: [RSM.shortTypeOption('scores'), RSM.markOption],
    onChange: function () { if (!$('tab-scores').hidden) { render(); } }
  });

  /* The folder lamp options, remembered by the viewer's browser */
  var DJ_KEY = 'rsm.folderDjLevel', ANIM_KEY = 'rsm.folderLampAnimation';
  function load(key) { try { return RSM.load(key) !== '0'; } catch (e) { return true; } }
  function save(key, on) { try { RSM.save(key, on ? '1' : '0'); } catch (e) { /* only for this visit */ } }
  var showDj = load(DJ_KEY), animate = load(ANIM_KEY);
  /* 未解禁を含める: list (and count in the folders and the breakdown) LOCKED / NOT DISPLAYED charts too */
  var LOCKED_KEY = 'rsm.scoreBreakdownLocked';
  var showLocked = (function () { try { return RSM.load(LOCKED_KEY) === '1'; } catch (e) { return false; } })();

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

  /* The clear lamp / DJ LEVEL breakdown of the listed charts: two stacked bars, the best on the left. A segment's tooltip has
     its count and the share of it or better, a click lists its charts */
  var BD_OPEN_KEY = 'rsm.scoreBreakdown', BD_ONEROW_KEY = 'rsm.scoreBreakdownOneRow';
  var bdSegs = [];
  function breakdownHtml(bar, charts, title) {
    return '<div class="bd-row"><span>' + RSM.wn(bar, bar === 'クリアランプ' ? 'クリア' : 'DJ LV') + '</span><div class="bd-bar">'
      + RSM.bdSegments(bar, charts, title, bdSegs) + '</div></div>';
  }
  function fitBreakdown() { RSM.bdFit(document.querySelectorAll('#sl-bd-bars .bd-seg')); }
  function renderBreakdown(rows, title) {
    bdSegs = [];
    $('sl-bd-note').innerHTML = rows.length ? RSM.n0(rows.length) + ' 譜面' : '';
    $('sl-bd-bars').innerHTML = !rows.length ? '<div class="bd-empty">譜面がありません</div>'
      : breakdownHtml('クリアランプ', rows, title) + breakdownHtml('DJ LEVEL', rows, title);
    fitBreakdown();
  }
  (function () {
    var d = $('sl-breakdown');
    try { if (RSM.load(BD_OPEN_KEY) === '0') { d.open = false; } } catch (e) { /* open */ }
    d.addEventListener('toggle', function () {
      try { RSM.save(BD_OPEN_KEY, d.open ? '1' : '0'); } catch (e) { /* only for this visit */ }
      if (d.open) { fitBreakdown(); }
    });
    /* 1段で表示: the two bars side by side */
    var oneRow = (function () { try { return RSM.load(BD_ONEROW_KEY) === '1'; } catch (e) { return false; } })();
    d.classList.toggle('onerow', oneRow);
    $('sl-bd-onerow').checked = oneRow;
    $('sl-bd-onerow').addEventListener('change', function () {
      d.classList.toggle('onerow', this.checked);
      try { RSM.save(BD_ONEROW_KEY, this.checked ? '1' : '0'); } catch (e) { /* only for this visit */ }
      fitBreakdown();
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
    if (!showLocked) { list = list.filter(RSM.unlocked); }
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
    if (RSM.sides().indexOf(state.side) < 0) { state.side = RSM.firstSide(); }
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
    /* The columns chosen (表示設定), with the difficulty tables' columns for the charts listed (not DOUBLE BATTLE); the sort stays on its column */
    var cols = [MARK_COL].concat(SET.shown(RSM.isDb(state.side) ? DB_COLS : COLS.concat(RSM.tableCols(all))));
    if (state.sortId == null || RSM.colIndex(cols, state.sortId) < 0) { rows = rows.slice().sort(RSM.byTitle); }
    RSM.table($('sl-list'), cols, rows, state, render, RSM.dimRow);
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
  /* A double click on a chart: its plays in the プレー履歴 tab (when the export has it) */
  $('sl-list').tBodies[0].addEventListener('dblclick', function (e) {
    var tr = e.target.closest('tr[data-ci]');
    if (tr && RSM.openPlays) { RSM.openPlays(Number(tr.dataset.ci)); }
  });
  if (RSM.openPlays) { $('sl-list').title = '譜面のダブルクリックで、その譜面のプレー履歴'; }

  /* A phone: the folder tree (and the folder lamp options) folded under a button showing the folder, closed when a folder is picked;
     the search box under 🔍 */
  var FOLDERS_KEY = 'rsm.scoreFolders';
  var foldersOpen = (function () { try { return RSM.load(FOLDERS_KEY) === '1'; } catch (e) { return false; } })();
  function setFolders(open) {
    foldersOpen = open;
    $('tab-scores').classList.toggle('folders-open', open);
    $('sl-folders').setAttribute('aria-expanded', open ? 'true' : 'false');
    try { RSM.save(FOLDERS_KEY, open ? '1' : '0'); } catch (e) { /* only for this visit */ }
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
  $('sl-anim').addEventListener('change', function () { animate = this.checked; save(ANIM_KEY, animate); document.body.classList.toggle('still-lamps', !animate); render(); });
  /* The lamp marks in the other lists (AC比較) follow 光らせる too */
  document.body.classList.toggle('still-lamps', !animate);
  $('sl-locked').checked = showLocked;
  $('sl-locked').addEventListener('change', function () { showLocked = this.checked; save(LOCKED_KEY, showLocked); render(); });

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
