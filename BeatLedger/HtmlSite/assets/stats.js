/* 統計 tab: the client's StatsCalculator (Stats.cs) on my scores. Click a number for the charts behind it */
(function () {
  'use strict';
  var RSM = window.RSM, $ = RSM.$, esc = RSM.esc;
  var CLEAR_ORDER = ['PERFECT CLEAR', 'FULLCOMBO CLEAR', 'EXHARD CLEAR', 'HARD CLEAR', 'CLEAR', 'EASY CLEAR', 'ASSIST CLEAR', 'FAILED', 'NO PLAY', 'LOCKED', 'NOT DISPLAYED'];
  var DJ_LEVEL_ORDER = ['MAX', 'AAA', 'AA', 'A', 'B', 'C', 'D', 'E', 'F', 'NO PLAY', 'LOCKED', 'NOT DISPLAYED'];
  var CLEAR_RATE_ROWS = 7, DJ_LEVEL_RATE_ROWS = 9;
  var state = { side: 'SP', view: 'bars', locked: false, transpose: { overall: false, level: false, series: true, folder: false }, sel: '', open: {} };
  var table = null;
  var phone = window.matchMedia('(max-width: 760px)');
  /* The views' names, and shorter ones on a phone */
  var VIEWS = { bars: ['帯グラフ', '帯'], overall: ['全体（譜面種別）', '全体'], level: ['Lv別', 'Lv'], series: ['シリーズ別', 'シリーズ'], folder: ['フォルダ×譜面種別', 'フォルダ'] };
  /* Sections folded by a tap on their heading (remembered by the viewer's browser) */
  var CLOSED_KEY = 'rsm.statsClosed';
  var closed = (function () { try { return JSON.parse(localStorage.getItem(CLOSED_KEY) || '{}') || {}; } catch (e) { return {}; } })();

  function count(rs, f) { var n = 0; rs.forEach(function (r) { if (f(r)) { n++; } }); return n; }
  function sum(rs, f) { var s = 0; rs.forEach(function (r) { s += f(r) || 0; }); return s; }
  function fmt(v) { return v == null ? '-' : RSM.f2(v); }
  function rate(n, total) { return total === 0 ? '-' : (n / total * 100).toFixed(2) + '%'; }
  function unlocked(rs) { return count(rs, RSM.unlocked); }

  /* categories: [[name, charts]], all: the Total column. Rows: { label, section, values, filter, sectionName } */
  function build(categories, all, includeLocked) {
    var db = RSM.isDb(state.side); /* DOUBLE BATTLE: no DJ POINT or clear rate */
    var cols = categories.map(function (c) { return c[1]; }).concat([all]);
    var t = { columns: categories.map(function (c) { return c[0]; }).concat(['Total']), colRows: cols, rows: [] };
    /* The columns' names on a phone: the chart types as B N H A L, Total as 計 */
    t.shortColumns = t.columns.map(function (c) { return c === 'Total' ? '計' : RSM.chartTypes.indexOf(c) >= 0 ? c.charAt(0) : c; });
    var section = '';
    var denom = includeLocked ? function (rs) { return rs.length; } : unlocked;
    var denomName = includeLocked ? '分母: 全譜面' : '分母: 解禁済み譜面';
    var denomShort = includeLocked ? '全譜面' : '解禁済み';
    var sectionKey = '';
    /* key: the section's key for folding; short: the name on a phone */
    function Section(key, label, short) { section = label; sectionKey = key; t.rows.push({ key: key, label: label, short: short || label, section: true }); }
    /* shortValue: the value on a phone (the DJ POINT totals without the decimals; the chart list's title has the full value) */
    function Row(label, value, filter, short, shortValue) {
      t.rows.push({ label: label, short: short || label, values: cols.map(value), shortValues: shortValue ? cols.map(shortValue) : null,
        filter: filter, sectionName: section, sectionKey: sectionKey });
    }
    function whole(v) { return RSM.n0(Math.floor(v)); }

    Section('count', db ? '譜面数' : '譜面数・DJ POINT', db ? '譜面数' : '譜面数・DJP');
    Row('譜面数', function (rs) { return RSM.n0(rs.length); }, function () { return true; });
    Row('解禁済み譜面数', function (rs) { return RSM.n0(unlocked(rs)); }, RSM.unlocked, '解禁済み');
    if (!db) {
      Row('1譜面の最大 DJ POINT', function (rs) {
        var m = null;
        rs.forEach(function (r) { if (r.djp != null && (m == null || r.djp > m)) { m = r.djp; } });
        return fmt(m);
      }, function (r) { return r.djp != null; }, '最大DJP');
      Row('DJ POINT 合計（全譜面）', function (rs) { return fmt(sum(rs, function (r) { return r.djp; })); }, function (r) { return r.djp != null; }, 'DJP計（全）',
        function (rs) { return whole(sum(rs, function (r) { return r.djp; })); });
      Row('DJ POINT 合計（曲ごとの最高譜面のみ）', function (rs) { return fmt(sum(rs, function (r) { return r.best ? r.djp : 0; })); }, function (r) { return r.best; }, 'DJP計（曲）',
        function (rs) { return whole(sum(rs, function (r) { return r.best ? r.djp : 0; })); });
    }
    Row('プレー回数の合計', function (rs) {
      return rs.some(function (r) { return r.pc != null; }) ? RSM.n0(sum(rs, function (r) { return r.pc; })) : '-';
    }, function (r) { return r.pc > 0; }, 'プレー回数');
    if (!db) Row('全国クリアレートの平均（値のある譜面）', function (rs) {
      var v = rs.filter(function (r) { return r.rate != null; });
      return v.length ? (sum(v, function (r) { return r.rate; }) / v.length).toFixed(2) + '%' : '-';
    }, function (r) { return r.rate != null; }, '全国CR平均');

    Section('mark', 'クリアマーク');
    CLEAR_ORDER.forEach(function (mark) {
      Row(mark, function (rs) { return RSM.n0(count(rs, function (r) { return r.cm === mark; })); }, function (r) { return r.cm === mark; }, RSM.shortMark(mark));
    });
    Section('markRate', 'クリアマーク（以上の割合、' + denomName + '）', 'クリアマーク 以上の割合（' + denomShort + '）');
    for (var i = 0; i < CLEAR_RATE_ROWS; i++) {
      (function (marks) {
        var f = function (r) { return marks.indexOf(r.cm) >= 0; };
        Row(marks[marks.length - 1] + ' 以上', function (rs) { return rate(count(rs, f), denom(rs)); }, f, RSM.shortMark(marks[marks.length - 1]) + ' 以上');
      })(CLEAR_ORDER.slice(0, i + 1));
    }

    Section('dj', 'DJ LEVEL');
    DJ_LEVEL_ORDER.forEach(function (level) {
      Row(level, function (rs) { return RSM.n0(count(rs, function (r) { return r.dl === level; })); }, function (r) { return r.dl === level; }, RSM.shortMark(level));
    });
    Section('djRate', 'DJ LEVEL（以上の割合、' + denomName + '）', 'DJ LEVEL 以上の割合（' + denomShort + '）');
    for (var j = 0; j < DJ_LEVEL_RATE_ROWS; j++) {
      (function (levels) {
        var f = function (r) { return levels.indexOf(r.dl) >= 0; };
        Row(levels[levels.length - 1] + ' 以上', function (rs) { return rate(count(rs, f), denom(rs)); }, f, RSM.shortMark(levels[levels.length - 1]) + ' 以上');
      })(DJ_LEVEL_ORDER.slice(0, j + 1));
    }
    return t;
  }

  /* Chart types that exist in the rows, in the fixed order (DP has no BEGINNER) */
  function byChartType(rows, types) {
    return types.map(function (t) { return [t, rows.filter(function (r) { return r.type === t; })]; });
  }
  function typesOf(rows) {
    return RSM.chartTypes.filter(function (t) { return rows.some(function (r) { return r.type === t; }); });
  }
  function groupBy(rows, key, name) {
    var map = {}, keys = [];
    rows.forEach(function (r) {
      var k = key(r);
      if (!map[k]) { map[k] = []; keys.push(k); }
      map[k].push(r);
    });
    keys.sort(function (a, b) { return a - b; });
    return keys.map(function (k) { return [name(map[k][0]), map[k]]; });
  }

  function tableFor() {
    var all = RSM.sideCharts(state.side), types = typesOf(all);
    switch (state.view) {
      case 'level':
        return build(groupBy(all, function (r) { return r.level; }, function (r) { return 'Lv' + r.level; }), all, state.locked);
      case 'series':
        return build(groupBy(all, function (r) { return r.seriesNo; }, function (r) { return r.seriesName; }), all, state.locked);
      case 'folder':
        if (!state.sel) { return null; }
        var rows = RSM.chartsOf(state.sel, state.side);
        return build(byChartType(rows, types), rows, state.locked);
      default:
        return build(byChartType(all, types), all, state.locked);
    }
  }

  function cell(ri, ci, v, total) {
    var r = table.rows[ri];
    return '<td class="num' + (total ? ' total' : '') + '" data-r="' + ri + '" data-c="' + ci + '">' + (r.shortValues ? RSM.wn(v, r.shortValues[ci]) : esc(v)) + '</td>';
  }

  /* Rows = metrics, columns = categories; or swapped (for many categories such as series) */
  function renderTable() {
    var el = $('st-table');
    if (!table) { el.innerHTML = ''; return; }
    var last = table.columns.length - 1, h = '';
    if (!state.transpose[state.view]) {
      h += '<thead><tr><th>項目</th>' + table.columns.map(function (c, i) { return '<th' + (i === last ? ' class="total"' : '') + '>' + RSM.wn(c, table.shortColumns[i]) + '</th>'; }).join('') + '</tr></thead><tbody>';
      table.rows.forEach(function (r, ri) {
        if (r.section) {
          h += '<tr class="sec" data-k="' + r.key + '"><td colspan="' + (table.columns.length + 1) + '"><span class="tw">' + (closed[r.key] ? '▶' : '▼') + '</span> '
            + RSM.wn(r.label, r.short) + '</td></tr>';
          return;
        }
        if (closed[r.sectionKey]) { return; }
        h += '<tr><td>' + RSM.wn(r.label, r.short) + '</td>' + r.values.map(function (v, ci) { return cell(ri, ci, v, ci === last); }).join('') + '</tr>';
      });
    } else {
      var metrics = [], seen = {}, section = '', sectionShort = '';
      table.rows.forEach(function (r, ri) {
        if (r.section) { section = r.label; sectionShort = r.short; return; }
        /* NO PLAY / LOCKED appear in both the clear mark and DJ LEVEL sections */
        var dup = seen[r.label];
        seen[r.label] = true;
        metrics.push({ ri: ri, header: RSM.wn(dup ? r.label + '（' + section + '）' : r.label, dup ? r.short + '（' + sectionShort + '）' : r.short) });
      });
      h += '<thead><tr><th>分類</th>' + metrics.map(function (m) { return '<th>' + m.header + '</th>'; }).join('') + '</tr></thead><tbody>';
      table.columns.forEach(function (c, ci) {
        h += '<tr' + (ci === last ? ' class="total"' : '') + '><td>' + RSM.wn(c, table.shortColumns[ci]) + '</td>'
          + metrics.map(function (m) { return cell(m.ri, ci, table.rows[m.ri].values[ci], ci === last); }).join('') + '</tr>';
      });
    }
    el.innerHTML = h + '</tbody>';
  }

  /* 帯グラフ (as the client's StatsBars): a group's folders as rows, or a folder's chart types, each a stacked bar by clear lamp or
     DJ LEVEL (the breakdown's colors), the shares of two parts "or better" at the right. Its own folder selection (bars.sel / open);
     the options are remembered by the viewer's browser */
  var BARS_KEY = 'rsm.statsBars';
  var bars = (function () {
    var b = { sel: '', open: {}, dj: false, count: false, reverse: false, share: { lamp: ['EASY CLEAR', 'HARD CLEAR'], dj: ['AA', 'AAA'] } };
    try {
      var saved = JSON.parse(localStorage.getItem(BARS_KEY) || '{}') || {};
      b.dj = !!saved.dj; b.count = !!saved.count; b.reverse = !!saved.reverse;
      if (saved.share && saved.share.lamp) { b.share.lamp = saved.share.lamp; }
      if (saved.share && saved.share.dj) { b.share.dj = saved.share.dj; }
    } catch (e) { /* the defaults */ }
    return b;
  })();
  function saveBars() {
    try { localStorage.setItem(BARS_KEY, JSON.stringify({ dj: bars.dj, count: bars.count, reverse: bars.reverse, share: bars.share })); } catch (e) { /* only for this visit */ }
  }
  var barSegs = [];
  function barName() { return bars.dj ? 'DJ LEVEL' : 'クリアランプ'; }
  /* The share choices: the parts but the first (its share is just its own) */
  function shareParts() { return (bars.dj ? RSM.BD_DJ : RSM.BD_LAMPS).slice(1); }
  function shares() {
    var parts = shareParts(), picked = bars.dj ? bars.share.dj : bars.share.lamp;
    return [0, 1].map(function (i) {
      return parts.filter(function (p) { return p[0] === picked[i]; })[0] || parts[i === 0 ? Math.min(3, parts.length - 1) : 1];
    });
  }
  /* The first folder selection: the level group */
  function defaultBarSel() {
    var g = RSM.groups.filter(function (x) { return x.name === 'Lv別'; })[0] || RSM.groups[0];
    return g ? 'g' + g.id : '';
  }
  /* The rows: [{ label, rows, total, key }]. A group: its folders with charts of the side and their total; a folder: its chart types */
  function barItems() {
    var f = RSM.findFolder(bars.sel), items = [];
    if (!f || (f.group.side && f.group.side !== state.side)) { return items; }
    if (f.folder) {
      var rows = RSM.folderCharts(f.folder, state.side);
      typesOf(rows).forEach(function (t) { items.push({ label: t, rows: rows.filter(function (r) { return r.type === t; }) }); });
      items.push({ label: '合計', rows: rows, total: true });
      return items;
    }
    var all = [], seen = new Set();
    f.group.folders.forEach(function (x) {
      var rs = RSM.folderCharts(x, state.side);
      if (!rs.length) { return; }
      items.push({ label: x.name, rows: rs, key: 'f' + x.id });
      rs.forEach(function (r) { if (!seen.has(r)) { seen.add(r); all.push(r); } });
    });
    if (items.length) { items.push({ label: '合計', rows: all, total: true }); }
    return items;
  }
  function barsTitle() {
    var f = RSM.findFolder(bars.sel);
    return !f ? '' : f.folder ? f.group.name + ' / ' + f.folder.name : f.group.name;
  }
  function renderBars() {
    var bar = barName(), sh = shares(), title = RSM.sideName(state.side) + ' ' + barsTitle();
    RSM.seg($('st-bcolor'), bars.dj ? 'dj' : 'lamp', function (v) { bars.dj = v === 'dj'; saveBars(); render(); });
    RSM.seg($('st-blen'), bars.count ? 'count' : 'rate', function (v) { bars.count = v === 'count'; saveBars(); render(); });
    ['st-bshare1', 'st-bshare2'].forEach(function (id, i) {
      $(id).innerHTML = shareParts().map(function (p) { return '<option value="' + esc(p[0]) + '"' + (p === sh[i] ? ' selected' : '') + '>' + esc(p[1]) + '</option>'; }).join('');
    });
    $('st-breverse').checked = bars.reverse;
    var items = barItems();
    /* 逆順: the folders from the last (the total stays last) */
    if (bars.reverse) { items = items.filter(function (it) { return !it.total; }).reverse().concat(items.filter(function (it) { return it.total; })); }
    items = items.filter(function (it) { return !(bars.count && it.total); });
    var counted = items.map(function (it) { return state.locked ? it.rows : it.rows.filter(RSM.unlocked); });
    var max = 1;
    items.forEach(function (it, i) { if (!it.total && counted[i].length > max) { max = counted[i].length; } });
    barSegs = [];
    var total = items.filter(function (it) { return it.total; })[0];
    $('st-caption').textContent = !bars.sel ? 'フォルダを選択してください' : title + (total ? ': ' + RSM.n0(total.rows.length) + ' 譜面' : '');
    if (!items.length) { $('st-bars').innerHTML = '<div class="bd-empty">譜面がありません</div>'; return; }
    var h = '<div class="sb-row sb-head"><span class="sb-name"></span><span class="sb-n">譜面数</span><span class="sb-cell"></span>'
      + sh.map(function (p) { return '<span class="sb-s">' + RSM.wn(p[1] + ' 以上', p[1]) + '</span>'; }).join('') + '</div>';
    items.forEach(function (it, i) {
      var c = counted[i];
      var name = it.key ? '<button type="button" class="sb-link" data-k="' + it.key + '" title="' + esc(it.label) + '（タップで譜面の種類ごとに表示）">'
        + RSM.wn(it.label, RSM.shortMark(it.label)) + '</button>' : RSM.wn(it.label, RSM.shortMark(it.label));
      h += '<div class="sb-row' + (it.total ? ' total' : '') + '"><span class="sb-name">' + name + '</span><span class="sb-n">' + RSM.n0(c.length) + '</span>'
        + '<span class="sb-cell">' + (c.length
          ? '<span class="bd-bar" style="width:' + (bars.count ? (c.length / max * 100).toFixed(2) : 100) + '%">'
            + RSM.bdSegments(bar, c, title + ' / ' + it.label, barSegs) + '</span>'
          : '<span class="bd-empty">解禁済みの譜面がありません</span>') + '</span>'
        + sh.map(function (p) { return '<span class="sb-s">' + (c.length ? RSM.bdPct(RSM.bdAtLeast(bar, c, p[0]), c.length) : '-') + '</span>'; }).join('')
        + '</div>';
    });
    $('st-bars').innerHTML = h;
    RSM.bdFit($('st-bars').querySelectorAll('.bd-seg'));
  }
  $('st-bars').addEventListener('click', function (e) {
    var s = e.target.closest('.bd-seg');
    if (s && barSegs[+s.dataset.i]) { RSM.showCharts(barSegs[+s.dataset.i].title, barSegs[+s.dataset.i].rows); return; }
    var link = e.target.closest('.sb-link');
    if (link) {
      var f = RSM.findFolder(link.dataset.k);
      bars.sel = link.dataset.k;
      if (f) { bars.open[f.group.id] = true; }
      render();
    }
  });
  $('st-breverse').addEventListener('change', function () { bars.reverse = this.checked; saveBars(); render(); });
  ['st-bshare1', 'st-bshare2'].forEach(function (id, i) {
    $(id).addEventListener('change', function () {
      var picked = shares().map(function (p) { return p[0]; });
      picked[i] = this.value;
      if (bars.dj) { bars.share.dj = picked; } else { bars.share.lamp = picked; }
      saveBars();
      render();
    });
  });
  window.addEventListener('resize', function () { if (state.view === 'bars' && !$('tab-stats').hidden) { RSM.bdFit($('st-bars').querySelectorAll('.bd-seg')); } });

  function render() {
    if (RSM.sides().indexOf(state.side) < 0) { state.side = 'SP'; }
    RSM.sideButtons($('st-side'));
    RSM.seg($('st-side'), state.side, function (v) { state.side = v; render(); });
    RSM.seg($('st-view'), state.view, function (v) { state.view = v; render(); });
    $('st-locked').checked = state.locked;
    $('st-transpose').checked = state.transpose[state.view];
    var folder = state.view === 'folder', isBars = state.view === 'bars';
    /* The tree of the folder view, or the bars' own selection */
    var tree = isBars ? bars : state;
    $('st-tree').hidden = !folder && !isBars;
    $('st-transpose-label').hidden = isBars;
    $('st-bopts').hidden = !isBars;
    $('st-bars').hidden = !isBars;
    $('st-table').hidden = isBars;
    if (isBars) {
      var bf = bars.sel && RSM.findFolder(bars.sel);
      if (!bf || (bf.group.side && bf.group.side !== state.side)) { bars.sel = defaultBarSel(); bf = RSM.findFolder(bars.sel); }
      if (bf && !bars.opened) { bars.open[bf.group.id] = true; bars.opened = true; }
      RSM.folderTree($('st-tree'), state.side, bars, function (k) { bars.sel = k; if (phone.matches) { setFolders(false); } render(); });
    }
    if (folder) {
      if (!state.sel) {
        /* First view: the first series folder */
        var g = RSM.groups.filter(function (x) { return x.name === 'シリーズ別'; })[0] || RSM.groups[0];
        if (g && g.folders.length) { state.sel = 'f' + g.folders[0].id; state.open[g.id] = true; }
      }
      RSM.folderTree($('st-tree'), state.side, state, function (k) { state.sel = k; if (phone.matches) { setFolders(false); } render(); });
    }
    $('tab-stats').classList.toggle('folder-view', folder || isBars);
    var f = (folder || isBars) && tree.sel && RSM.findFolder(tree.sel);
    $('st-folders').innerHTML = '📁 ' + (!tree.sel ? 'フォルダを選ぶ' : f && f.folder ? esc(f.group.name) + ' / ' + RSM.wn(f.folder.name, RSM.shortMark(f.folder.name))
      : isBars && f ? esc(f.group.name) : esc(RSM.folderLabel(tree.sel))) + (tree.sel && !(isBars && f && !f.folder) ? '（' + RSM.chartsOf(tree.sel, state.side).length + '）' : '')
      + ' <span class="tw">' + (foldersOpen ? '▲' : '▼') + '</span>';
    $('st-more').classList.toggle('changed', state.locked || state.transpose[state.view] !== DEFAULT_TRANSPOSE[state.view]);
    if (isBars) {
      table = null;
      renderBars();
      RSM.setHash(['stats', state.side, 'bars', bars.sel]);
      return;
    }
    table = tableFor();
    $('st-caption').textContent = RSM.sideName(state.side) + ' ' + (folder
      ? (state.sel ? RSM.folderLabel(state.sel) + ': ' + RSM.chartsOf(state.sel, state.side).length + ' 譜面' : 'フォルダを選択してください')
      : VIEWS[state.view][0]);
    renderTable();
    RSM.setHash(['stats', state.side, state.view, folder ? state.sel : '']);
  }

  /* The view buttons: shorter on a phone */
  Array.prototype.forEach.call($('st-view').querySelectorAll('button'), function (b) { b.innerHTML = RSM.wn(VIEWS[b.dataset.v][0], VIEWS[b.dataset.v][1]); });
  var DEFAULT_TRANSPOSE = { overall: false, level: false, series: true, folder: false };
  /* A phone: the two checks folded under ⚙, the folder tree under the folder's button (closed when a folder is picked) */
  $('st-more').addEventListener('click', function () { $('tab-stats').querySelector('.filters').classList.toggle('open'); });
  var FOLDERS_KEY = 'rsm.statsFolders';
  var foldersOpen = (function () { try { return localStorage.getItem(FOLDERS_KEY) === '1'; } catch (e) { return false; } })();
  function setFolders(open) {
    foldersOpen = open;
    $('tab-stats').classList.toggle('folders-open', open);
    $('st-folders').setAttribute('aria-expanded', open ? 'true' : 'false');
    try { localStorage.setItem(FOLDERS_KEY, open ? '1' : '0'); } catch (e) { /* only for this visit */ }
  }
  setFolders(foldersOpen);
  $('st-folders').addEventListener('click', function () { setFolders(!foldersOpen); render(); });
  function onPhoneChange() { if (!$('tab-stats').hidden) { render(); } }
  if (phone.addEventListener) { phone.addEventListener('change', onPhoneChange); } else if (phone.addListener) { phone.addListener(onPhoneChange); }

  $('st-locked').addEventListener('change', function () { state.locked = this.checked; render(); });
  $('st-transpose').addEventListener('change', function () { state.transpose[state.view] = this.checked; render(); });
  $('st-table').addEventListener('click', function (e) {
    var sec = e.target.closest('tr.sec');
    if (sec) {
      closed[sec.dataset.k] = !closed[sec.dataset.k];
      if (!closed[sec.dataset.k]) { delete closed[sec.dataset.k]; }
      try { localStorage.setItem(CLOSED_KEY, JSON.stringify(closed)); } catch (e2) { /* only for this visit */ }
      renderTable();
      return;
    }
    var td = e.target.closest('td.num');
    if (!td || !table) { return; }
    var row = table.rows[Number(td.dataset.r)], ci = Number(td.dataset.c);
    if (!row || !row.filter) { return; }
    RSM.showCharts(RSM.sideName(state.side) + ' ' + table.columns[ci] + ' / ' + (row.sectionName ? row.sectionName + ': ' : '') + row.label
      + (row.shortValues ? ' ' + row.values[ci] : ''),
      table.colRows[ci].filter(row.filter));
  });

  /* #stats/SP/series, #stats/DP/folder/f12 */
  RSM.tabs.stats = {
    show: function (args) {
      if (RSM.sides().indexOf(args[0]) >= 0) { state.side = args[0]; }
      state.view = ['bars', 'overall', 'level', 'series', 'folder'].indexOf(args[1]) >= 0 ? args[1] : state.view;
      var f = args[2] && RSM.findFolder(args[2]);
      if (f && state.view === 'bars') { bars.sel = args[2]; bars.open[f.group.id] = true; bars.opened = true; } else if (f) { state.sel = args[2]; state.open[f.group.id] = true; }
      render();
    }
  };
})();
