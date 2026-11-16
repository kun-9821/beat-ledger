/* 統計 tab: the client's StatsCalculator (Stats.cs) on my scores. Click a number for the charts behind it */
(function () {
  'use strict';
  var RSM = window.RSM, $ = RSM.$, esc = RSM.esc;
  var CLEAR_ORDER = ['PERFECT CLEAR', 'FULLCOMBO CLEAR', 'EXHARD CLEAR', 'HARD CLEAR', 'CLEAR', 'EASY CLEAR', 'ASSIST CLEAR', 'FAILED', 'NO PLAY', 'LOCKED', 'NOT DISPLAYED'];
  var DJ_LEVEL_ORDER = ['MAX', 'AAA', 'AA', 'A', 'B', 'C', 'D', 'E', 'F', 'NO PLAY', 'LOCKED', 'NOT DISPLAYED'];
  var CLEAR_RATE_ROWS = 7, DJ_LEVEL_RATE_ROWS = 9;
  var state = { side: 'SP', view: 'overall', locked: false, transpose: { overall: false, level: false, series: true, folder: false }, sel: '', open: {} };
  var table = null;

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
    var section = '';
    var denom = includeLocked ? function (rs) { return rs.length; } : unlocked;
    var denomName = includeLocked ? '分母: 全譜面' : '分母: 解禁済み譜面';
    function Section(label) { section = label; t.rows.push({ label: label, section: true }); }
    function Row(label, value, filter) { t.rows.push({ label: label, values: cols.map(value), filter: filter, sectionName: section }); }

    Section(db ? '譜面数' : '譜面数・DJ POINT');
    Row('譜面数', function (rs) { return RSM.n0(rs.length); }, function () { return true; });
    Row('解禁済み譜面数', function (rs) { return RSM.n0(unlocked(rs)); }, RSM.unlocked);
    if (!db) {
      Row('1譜面の最大 DJ POINT', function (rs) {
        var m = null;
        rs.forEach(function (r) { if (r.djp != null && (m == null || r.djp > m)) { m = r.djp; } });
        return fmt(m);
      }, function (r) { return r.djp != null; });
      Row('DJ POINT 合計（全譜面）', function (rs) { return fmt(sum(rs, function (r) { return r.djp; })); }, function (r) { return r.djp != null; });
      Row('DJ POINT 合計（曲ごとの最高譜面のみ）', function (rs) { return fmt(sum(rs, function (r) { return r.best ? r.djp : 0; })); }, function (r) { return r.best; });
    }
    Row('プレー回数の合計', function (rs) {
      return rs.some(function (r) { return r.pc != null; }) ? RSM.n0(sum(rs, function (r) { return r.pc; })) : '-';
    }, function (r) { return r.pc > 0; });
    if (!db) Row('全国クリアレートの平均（値のある譜面）', function (rs) {
      var v = rs.filter(function (r) { return r.rate != null; });
      return v.length ? (sum(v, function (r) { return r.rate; }) / v.length).toFixed(2) + '%' : '-';
    }, function (r) { return r.rate != null; });

    Section('クリアマーク');
    CLEAR_ORDER.forEach(function (mark) {
      Row(mark, function (rs) { return RSM.n0(count(rs, function (r) { return r.cm === mark; })); }, function (r) { return r.cm === mark; });
    });
    Section('クリアマーク（以上の割合、' + denomName + '）');
    for (var i = 0; i < CLEAR_RATE_ROWS; i++) {
      (function (marks) {
        var f = function (r) { return marks.indexOf(r.cm) >= 0; };
        Row(marks[marks.length - 1] + ' 以上', function (rs) { return rate(count(rs, f), denom(rs)); }, f);
      })(CLEAR_ORDER.slice(0, i + 1));
    }

    Section('DJ LEVEL');
    DJ_LEVEL_ORDER.forEach(function (level) {
      Row(level, function (rs) { return RSM.n0(count(rs, function (r) { return r.dl === level; })); }, function (r) { return r.dl === level; });
    });
    Section('DJ LEVEL（以上の割合、' + denomName + '）');
    for (var j = 0; j < DJ_LEVEL_RATE_ROWS; j++) {
      (function (levels) {
        var f = function (r) { return levels.indexOf(r.dl) >= 0; };
        Row(levels[levels.length - 1] + ' 以上', function (rs) { return rate(count(rs, f), denom(rs)); }, f);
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
    return '<td class="num' + (total ? ' total' : '') + '" data-r="' + ri + '" data-c="' + ci + '">' + esc(v) + '</td>';
  }

  /* Rows = metrics, columns = categories; or swapped (for many categories such as series) */
  function renderTable() {
    var el = $('st-table');
    if (!table) { el.innerHTML = ''; return; }
    var last = table.columns.length - 1, h = '';
    if (!state.transpose[state.view]) {
      h += '<thead><tr><th>項目</th>' + table.columns.map(function (c, i) { return '<th' + (i === last ? ' class="total"' : '') + '>' + esc(c) + '</th>'; }).join('') + '</tr></thead><tbody>';
      table.rows.forEach(function (r, ri) {
        if (r.section) { h += '<tr class="sec"><td colspan="' + (table.columns.length + 1) + '">' + esc(r.label) + '</td></tr>'; return; }
        h += '<tr><td>' + esc(r.label) + '</td>' + r.values.map(function (v, ci) { return cell(ri, ci, v, ci === last); }).join('') + '</tr>';
      });
    } else {
      var metrics = [], seen = {}, section = '';
      table.rows.forEach(function (r, ri) {
        if (r.section) { section = r.label; return; }
        /* NO PLAY / LOCKED appear in both the clear mark and DJ LEVEL sections */
        var header = seen[r.label] ? r.label + '（' + section + '）' : r.label;
        seen[r.label] = true;
        metrics.push({ ri: ri, header: header });
      });
      h += '<thead><tr><th>分類</th>' + metrics.map(function (m) { return '<th>' + esc(m.header) + '</th>'; }).join('') + '</tr></thead><tbody>';
      table.columns.forEach(function (c, ci) {
        h += '<tr' + (ci === last ? ' class="total"' : '') + '><td>' + esc(c) + '</td>'
          + metrics.map(function (m) { return cell(m.ri, ci, table.rows[m.ri].values[ci], ci === last); }).join('') + '</tr>';
      });
    }
    el.innerHTML = h + '</tbody>';
  }

  function render() {
    if (RSM.sides().indexOf(state.side) < 0) { state.side = 'SP'; }
    RSM.sideButtons($('st-side'));
    RSM.seg($('st-side'), state.side, function (v) { state.side = v; render(); });
    RSM.seg($('st-view'), state.view, function (v) { state.view = v; render(); });
    $('st-locked').checked = state.locked;
    $('st-transpose').checked = state.transpose[state.view];
    var folder = state.view === 'folder';
    $('st-tree').hidden = !folder;
    if (folder) {
      if (!state.sel) {
        /* First view: the first series folder */
        var g = RSM.groups.filter(function (x) { return x.name === 'シリーズ別'; })[0] || RSM.groups[0];
        if (g && g.folders.length) { state.sel = 'f' + g.folders[0].id; state.open[g.id] = true; }
      }
      RSM.folderTree($('st-tree'), state.side, state, function (k) { state.sel = k; render(); });
    }
    table = tableFor();
    $('st-caption').textContent = RSM.sideName(state.side) + ' ' + (folder
      ? (state.sel ? RSM.folderLabel(state.sel) + ': ' + RSM.chartsOf(state.sel, state.side).length + ' 譜面' : '左のフォルダを選択してください')
      : $('st-view').querySelector('.sel').textContent);
    renderTable();
    RSM.setHash(['stats', state.side, state.view, folder ? state.sel : '']);
  }

  $('st-locked').addEventListener('change', function () { state.locked = this.checked; render(); });
  $('st-transpose').addEventListener('change', function () { state.transpose[state.view] = this.checked; render(); });
  $('st-table').addEventListener('click', function (e) {
    var td = e.target.closest('td.num');
    if (!td || !table) { return; }
    var row = table.rows[Number(td.dataset.r)], ci = Number(td.dataset.c);
    if (!row || !row.filter) { return; }
    RSM.showCharts(RSM.sideName(state.side) + ' ' + table.columns[ci] + ' / ' + (row.sectionName ? row.sectionName + ': ' : '') + row.label,
      table.colRows[ci].filter(row.filter));
  });

  /* #stats/SP/series, #stats/DP/folder/f12 */
  RSM.tabs.stats = {
    show: function (args) {
      if (RSM.sides().indexOf(args[0]) >= 0) { state.side = args[0]; }
      state.view = ['overall', 'level', 'series', 'folder'].indexOf(args[1]) >= 0 ? args[1] : state.view;
      var f = args[2] && RSM.findFolder(args[2]);
      if (f) { state.sel = args[2]; state.open[f.group.id] = true; }
      render();
    }
  };
})();
