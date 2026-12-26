/* 統計 tab: the client's StatsCalculator (Stats.cs) on my scores. Click a number for the charts behind it */
(function () {
  'use strict';
  var RSM = window.RSM, $ = RSM.$, esc = RSM.esc;
  var CLEAR_ORDER = ['PERFECT CLEAR', 'FULLCOMBO CLEAR', 'EXHARD CLEAR', 'HARD CLEAR', 'CLEAR', 'EASY CLEAR', 'ASSIST CLEAR', 'FAILED', 'NO PLAY', 'LOCKED', 'NOT DISPLAYED'];
  var DJ_LEVEL_ORDER = ['MAX', 'AAA', 'AA', 'A', 'B', 'C', 'D', 'E', 'F', 'NO PLAY', 'LOCKED', 'NOT DISPLAYED'];
  var CLEAR_RATE_ROWS = 7, DJ_LEVEL_RATE_ROWS = 9;
  var state = { side: RSM.firstSide(), view: 'bars', locked: false, transpose: { overall: false, level: false, series: true, folder: false }, sel: '', open: {} };
  var table = null;
  var phone = window.matchMedia('(max-width: 760px)');
  /* The views' names, and shorter ones on a phone */
  var VIEWS = { bars: ['帯グラフ', '帯'], overall: ['全体（譜面種別）', '全体'], level: ['Lv別', 'Lv'], series: ['シリーズ別', 'シリーズ'], folder: ['フォルダ×譜面種別', 'フォルダ'] };
  /* Sections folded by a tap on their heading (remembered by the viewer's browser) */
  var CLOSED_KEY = 'rsm.statsClosed';
  var closed = (function () { try { return JSON.parse(RSM.load(CLOSED_KEY) || '{}') || {}; } catch (e) { return {}; } })();

  function count(rs, f) { var n = 0; rs.forEach(function (r) { if (f(r)) { n++; } }); return n; }
  function sum(rs, f) { var s = 0; rs.forEach(function (r) { s += f(r) || 0; }); return s; }
  function fmt(v) { return v == null ? '-' : RSM.f2(v); }
  function rate(n, total) { return total === 0 ? '-' : pct(n / total * 100); }
  /* 52.68%; a phone has one decimal (52.7%, 100% / 0% when exact, 99.9% short of all) to keep the columns narrow */
  function pct(p) {
    if (!phone.matches) { return p.toFixed(2) + '%'; }
    return (p === 100 || p === 0 ? String(p) : p > 99.9 ? '99.9' : p.toFixed(1)) + '%';
  }
  function unlocked(rs) { return count(rs, RSM.unlocked); }

  /* categories: [[name, charts, code]], all: the Total column. Rows: { label, section, values, filter, sectionName, code }.
     code: a cell's name in the address (cell=<row code>.<column code>): the row's section and its position there (mark3 = HARD CLEAR),
     the column's chart type letter, Lv12, s<series number> or T (Total) */
  function build(categories, all, includeLocked) {
    var db = RSM.isDb(state.side); /* DOUBLE BATTLE: no DJ POINT or clear rate */
    var cols = categories.map(function (c) { return c[1]; }).concat([all]);
    var t = { columns: categories.map(function (c) { return c[0]; }).concat(['Total']), colRows: cols, rows: [],
      colCodes: categories.map(function (c) { return String(c[2]); }).concat(['T']) };
    /* The columns' names on a phone: the chart types as B N H A L, Total as 計 */
    t.shortColumns = t.columns.map(function (c) { return c === 'Total' ? '計' : RSM.chartTypes.indexOf(c) >= 0 ? c.charAt(0) : c; });
    var section = '';
    var denom = includeLocked ? function (rs) { return rs.length; } : unlocked;
    var denomName = includeLocked ? '分母: 全譜面' : '分母: 解禁済み譜面';
    var denomShort = includeLocked ? '全譜面' : '解禁済み';
    var sectionKey = '', inSection = 0;
    /* key: the section's key for folding; short: the name on a phone */
    function Section(key, label, short) { section = label; sectionKey = key; inSection = 0; t.rows.push({ key: key, label: label, short: short || label, section: true }); }
    /* shortValue: the value on a phone (the DJ POINT totals without the decimals; the chart list's title has the full value) */
    function Row(label, value, filter, short, shortValue) {
      t.rows.push({ label: label, short: short || label, values: cols.map(value), shortValues: shortValue ? cols.map(shortValue) : null,
        filter: filter, sectionName: section, sectionKey: sectionKey, code: sectionKey + (inSection++) });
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
      return v.length ? pct(sum(v, function (r) { return r.rate; }) / v.length) : '-';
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
    return types.map(function (t) { return [t, rows.filter(function (r) { return r.type === t; }), 'BNHAL'.charAt(RSM.chartTypes.indexOf(t))]; });
  }
  function typesOf(rows) {
    return RSM.chartTypes.filter(function (t) { return rows.some(function (r) { return r.type === t; }); });
  }
  function groupBy(rows, key, name, code) {
    var map = {}, keys = [];
    rows.forEach(function (r) {
      var k = key(r);
      if (!map[k]) { map[k] = []; keys.push(k); }
      map[k].push(r);
    });
    keys.sort(function (a, b) { return a - b; });
    return keys.map(function (k) { return [name(map[k][0]), map[k], code(map[k][0])]; });
  }

  function tableFor() {
    var all = RSM.sideCharts(state.side), types = typesOf(all);
    switch (state.view) {
      case 'level':
        return build(groupBy(all, function (r) { return r.level; }, function (r) { return 'Lv' + r.level; }, function (r) { return 'Lv' + r.level; }), all, state.locked);
      case 'series':
        return build(groupBy(all, function (r) { return r.seriesNo; }, function (r) { return r.seriesName; }, function (r) { return 's' + r.seriesNo; }), all, state.locked);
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

  /* 帯グラフ (as the client's StatsBars): a group's folders as rows, or a folder's chart types (with each song's highest chart and the
     DJ POINT charts), each a stacked bar by clear lamp or DJ LEVEL (the breakdown's colors; 両方（行ごと）: both bars in each row,
     両方（上下）: the clear lamp table, then the DJ LEVEL one), the shares "or better" at the right
     (those checked in 右の割合: ASSIST .. EXH / B .. MAX- by default, EASY・HARD / AA・AAA on a phone). Its own folder selection (bars.sel / open). The
     options and the columns' widths (dragged on the header; a double click fits again) are remembered by the viewer's browser */
  var BARS_KEY = 'rsm.statsBars';
  var bars = (function () {
    var b = { sel: '', open: {}, color: 'lamp', count: false, reverse: false, cols: { lamp: null, dj: null }, w: {} };
    try {
      var saved = JSON.parse(RSM.load(BARS_KEY) || '{}') || {};
      b.color = ['lamp', 'dj', 'pair', 'split'].indexOf(saved.color) >= 0 ? saved.color : saved.dj ? 'dj' : 'lamp'; b.count = !!saved.count; b.reverse = !!saved.reverse;
      if (saved.cols) { b.cols.lamp = saved.cols.lamp || null; b.cols.dj = saved.cols.dj || null; }
      /* B or better was added (shown by default): a choice equal to the former defaults (A .. MAX-) gets it once */
      if (!saved.djB && b.cols.dj && b.cols.dj.join() === 'A,AA,AAA,MAX-') { b.cols.dj = ['B'].concat(b.cols.dj); }
      if (saved.w) { b.w = saved.w; }
    } catch (e) { /* the defaults */ }
    return b;
  })();
  function saveBars() {
    try { RSM.save(BARS_KEY, JSON.stringify({ color: bars.color, count: bars.count, reverse: bars.reverse, cols: bars.cols, w: bars.w, djB: true })); } catch (e) { /* only for this visit */ }
  }
  var barSegs = [], shareCells = [];
  var LAMP = 'クリアランプ', DJ = 'DJ LEVEL';
  /* The bars of each row (両方（行ごと）) or of the tables one after the other (両方（上下）) */
  function barList() { return bars.color === 'dj' ? [DJ] : bars.color === 'lamp' ? [LAMP] : [LAMP, DJ]; }
  /* The short name of a bar beside it or above its table */
  function tagOf(bar) { return bar === DJ ? 'DJ LV' : 'クリア'; }
  function allShares(bar) { return bar === DJ ? RSM.BD_DJ_SHARES : RSM.BD_LAMP_SHARES; }
  /* A bar's shares shown, in the fixed order */
  function shares(bar) {
    var dj = bar === DJ, picked = dj ? bars.cols.dj : bars.cols.lamp;
    if (!picked) { picked = phone.matches ? (dj ? ['AA', 'AAA'] : ['EASY', 'HARD']) : allShares(bar).filter(function (x) { return !x[3]; }).map(function (x) { return x[0]; }); }
    return allShares(bar).filter(function (x) { return picked.indexOf(x[0]) >= 0; });
  }
  /* The first folder selection: the level group */
  function defaultBarSel() {
    var g = RSM.groups.filter(function (x) { return x.name === 'Lv別'; })[0] || RSM.groups[0];
    return g ? 'g' + g.id : '';
  }
  /* Each song's highest chart type of the side (DOUBLE BATTLE: of its SP charts), as the score list's 最上位譜面 */
  var topType = {};
  RSM.charts.forEach(function (r) {
    var k = r.songId + r.side;
    if (topType[k] == null || r.typeIdx > topType[k]) { topType[k] = r.typeIdx; }
  });
  function isTop(r) { return r.typeIdx === topType[r.songId + (RSM.isDb(state.side) ? 'SP' : r.side)]; }
  /* The rows: [{ label, rows, total, key }]. A group: its folders with charts of the side and their total; a folder: its chart types,
     最上位譜面, DJP対象 (not in DOUBLE BATTLE) and the total */
  function barItems() {
    var f = RSM.findFolder(bars.sel), items = [];
    if (!f || (f.group.side && f.group.side !== state.side)) { return items; }
    if (f.folder) {
      var rows = RSM.folderCharts(f.folder, state.side);
      typesOf(rows).forEach(function (t) { items.push({ label: t, rows: rows.filter(function (r) { return r.type === t; }) }); });
      items.push({ label: '最上位譜面', rows: rows.filter(isTop) });
      if (!RSM.isDb(state.side)) { items.push({ label: 'DJP対象', rows: rows.filter(function (r) { return r.best; }) }); }
      items.push({ label: '合計', rows: rows, total: true });
      return items.filter(function (it) { return it.rows.length; });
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
  /* The columns' widths: dragged ones (px), else what fits the texts (measured after drawing); a phone keeps its own narrow ones */
  var COLS = ['name', 'n', 's'];
  function applyWidths(fit) {
    var el = $('st-bars');
    COLS.forEach(function (c) {
      var w = bars.w[c] || (fit ? fit[c] : null);
      if (w) { el.style.setProperty('--sb-' + c + '-w', w + 'px'); } else { el.style.removeProperty('--sb-' + c + '-w'); }
    });
  }
  function fitWidths() {
    var el = $('st-bars');
    COLS.forEach(function (c) { if (!bars.w[c]) { el.style.removeProperty('--sb-' + c + '-w'); } });
    var fit = {};
    [['name', '.sb-name'], ['n', '.sb-n'], ['s', '.sb-s']].forEach(function (x) {
      var m = 0;
      Array.prototype.forEach.call(el.querySelectorAll(x[1]), function (e) { m = Math.max(m, Math.ceil(e.scrollWidth)); });
      fit[x[0]] = m ? m + 4 : null;
    });
    applyWidths(fit);
  }
  function renderBars() {
    var list = barList(), title = RSM.sideName(state.side) + ' ' + barsTitle();
    var sets = {};
    list.forEach(function (bar) { sets[bar] = shares(bar); });
    /* Every line has as many share cells (empty ones after the fewer), so that the bars end at the same place */
    var nCols = Math.max.apply(null, list.map(function (bar) { return sets[bar].length; }));
    var pair = bars.color === 'pair', blocks = bars.color === 'split' ? list.map(function (bar) { return [bar]; }) : [list];
    RSM.seg($('st-bcolor'), bars.color, function (v) { bars.color = v; saveBars(); render(); });
    RSM.seg($('st-blen'), bars.count ? 'count' : 'rate', function (v) { bars.count = v === 'count'; saveBars(); render(); });
    $('st-bcols-list').innerHTML = list.map(function (bar) {
      return (list.length > 1 ? '<div class="sb-cols-head">' + tagOf(bar) + '</div>' : '') + allShares(bar).map(function (x) {
        return '<label><input type="checkbox" data-bar="' + bar + '" value="' + esc(x[0]) + '"' + (sets[bar].indexOf(x) >= 0 ? ' checked' : '') + '> ' + esc(RSM.shareText(x)) + '</label>';
      }).join('');
    }).join('');
    $('st-breverse').checked = bars.reverse;
    var items = barItems();
    /* 逆順: the folders from the last (the total stays last) */
    if (bars.reverse) { items = items.filter(function (it) { return !it.total; }).reverse().concat(items.filter(function (it) { return it.total; })); }
    items = items.filter(function (it) { return !(bars.count && it.total); });
    var counted = items.map(function (it) { return state.locked ? it.rows : it.rows.filter(RSM.unlocked); });
    var max = 1;
    items.forEach(function (it, i) { if (!it.total && counted[i].length > max) { max = counted[i].length; } });
    barSegs = [];
    shareCells = [];
    var total = items.filter(function (it) { return it.total; })[0];
    $('st-caption').textContent = !bars.sel ? 'フォルダを選択してください' : title + (total ? ': ' + RSM.n0(countOf(total.rows)) + ' 譜面' : '');
    if (!items.length) { $('st-bars').innerHTML = '<div class="bd-empty">譜面がありません</div>'; return; }
    var grip = function (c) { return '<span class="sb-grip" data-c="' + c + '" title="ドラッグで列の幅を変えます（ダブルクリックで元の幅）"></span>'; };
    var pad = function (k) { var e = ''; for (; k < nCols; k++) { e += '<span class="sb-s"></span>'; } return e; };
    var tag = function (bar) { return pair ? '<span class="sb-tag">' + tagOf(bar) + '</span>' : ''; };
    /* One bar's line: (両方（行ごと）: its name,) the bar and its shares */
    function line(bar, it, c) {
      var sh = sets[bar];
      /* A bar with fewer shares than the other: its columns at the right */
      return tag(bar) + '<span class="sb-cell">' + (c.length
          ? '<span class="bd-bar" style="width:' + (bars.count ? (c.length / max * 100).toFixed(2) : 100) + '%">'
            + RSM.bdSegments(bar, c, title + ' / ' + it.label, barSegs) + '</span>'
          : (bar === list[0] ? '<span class="bd-empty">解禁済みの譜面がありません</span>' : '')) + '</span>'
        + pad(sh.length) + sh.map(function (x) {
          if (!c.length) { return '<span class="sb-s">-</span>'; }
          var rows = c.filter(x[1]), detail = x[0] === 'MAX' ? null : RSM.bdDetail(rows, bar);
          shareCells.push({ title: title + ' / ' + it.label + ' / ' + bar + ': ' + RSM.shareText(x) + (detail ? '（' + detail + '）' : ''), rows: rows });
          return '<span class="sb-s sb-sc" data-i="' + (shareCells.length - 1) + '" title="' + esc(it.label + '\n' + RSM.shareText(x) + ': ' + RSM.n0(rows.length) + ' / '
            + RSM.n0(c.length) + ' 譜面' + (detail ? '\nうち ' + detail : '') + '\nクリックで譜面の一覧') + '">' + RSM.bdPct(rows.length, c.length) + '</span>';
        }).join('');
    }
    var h = '';
    blocks.forEach(function (bs, bi) {
      var heads = bs.map(function (bar, k) {
        return tag(bar) + '<span class="sb-cell"></span>' + pad(sets[bar].length) + sets[bar].map(function (x, j) {
          return '<span class="sb-s">' + (j === 0 && k === 0 ? grip('s') : '') + RSM.wn(RSM.shareHead(x), x[0]) + '</span>';
        }).join('');
      });
      var nameHead = blocks.length > 1 ? '<b class="sb-block">' + tagOf(bs[0]) + '</b>' : '';
      h += '<div class="sb-row sb-head' + (bi > 0 ? ' sb-next' : '') + '"><span class="sb-name">' + nameHead + grip('name') + '</span><span class="sb-n">譜面数' + grip('n') + '</span>'
        + (bs.length > 1 ? '<span class="sb-lines">' + heads.map(function (x) { return '<span class="sb-line">' + x + '</span>'; }).join('') + '</span>' : heads[0]) + '</div>';
      items.forEach(function (it, i) {
        var c = counted[i];
        var name = it.key ? '<button type="button" class="sb-link" data-k="' + it.key + '" title="' + esc(it.label) + '（タップで譜面の種類ごとに表示）">'
          + RSM.wn(it.label, RSM.shortMark(it.label)) + '</button>' : RSM.wn(it.label, RSM.shortMark(it.label));
        h += '<div class="sb-row' + (it.total ? ' total' : '') + (bs.length > 1 ? ' sb-pair' : '') + '"><span class="sb-name">' + name + '</span><span class="sb-n">' + RSM.n0(c.length) + '</span>'
          + (bs.length > 1 ? '<span class="sb-lines">' + bs.map(function (bar) { return '<span class="sb-line">' + line(bar, it, c) + '</span>'; }).join('') + '</span>' : line(bs[0], it, c))
          + '</div>';
      });
    });
    $('st-bars').innerHTML = h;
    fitWidths();
    RSM.bdFit($('st-bars').querySelectorAll('.bd-seg'));
  }
  $('st-bars').addEventListener('click', function (e) {
    var s = e.target.closest('.bd-seg');
    if (s && barSegs[+s.dataset.i]) { RSM.showCharts(barSegs[+s.dataset.i].title, barSegs[+s.dataset.i].rows); return; }
    var cell = e.target.closest('.sb-sc');
    if (cell && shareCells[+cell.dataset.i]) { RSM.showCharts(shareCells[+cell.dataset.i].title, shareCells[+cell.dataset.i].rows); return; }
    var link = e.target.closest('.sb-link');
    if (link) {
      var f = RSM.findFolder(link.dataset.k);
      bars.sel = link.dataset.k;
      if (f) { bars.open[f.group.id] = true; }
      render();
    }
  });
  /* Dragging a header's grip: the name / count column's right edge, or the shares' left edge (each share as wide) */
  $('st-bars').addEventListener('pointerdown', function (e) {
    var g = e.target.closest('.sb-grip');
    if (!g) { return; }
    e.preventDefault();
    var c = g.dataset.c, cellEl = g.parentNode, row = cellEl.parentNode, n = row.querySelectorAll('.sb-s').length;
    g.setPointerCapture(e.pointerId);
    g.classList.add('drag');
    function move(ev) {
      var r = cellEl.getBoundingClientRect(), rr = row.getBoundingClientRect();
      var w = c === 's' ? (rr.right - ev.clientX) / Math.max(n, 1) : ev.clientX - r.left;
      bars.w[c] = Math.max(Math.round(w), 24);
      applyWidths();
      RSM.bdFit($('st-bars').querySelectorAll('.bd-seg'));
    }
    function up() {
      g.removeEventListener('pointermove', move);
      g.removeEventListener('pointerup', up);
      g.classList.remove('drag');
      saveBars();
    }
    g.addEventListener('pointermove', move);
    g.addEventListener('pointerup', up);
  });
  $('st-bars').addEventListener('dblclick', function (e) {
    var g = e.target.closest('.sb-grip');
    if (!g) { return; }
    delete bars.w[g.dataset.c];
    saveBars();
    fitWidths();
    RSM.bdFit($('st-bars').querySelectorAll('.bd-seg'));
  });
  $('st-bcols-list').addEventListener('change', function () {
    var pick = function (bar) {
      return Array.prototype.map.call(document.querySelectorAll('#st-bcols-list input[data-bar="' + bar + '"]:checked'), function (x) { return x.value; });
    };
    barList().forEach(function (bar) { if (bar === DJ) { bars.cols.dj = pick(bar); } else { bars.cols.lamp = pick(bar); } });
    saveBars();
    render();
  });
  $('st-breverse').addEventListener('change', function () { bars.reverse = this.checked; saveBars(); render(); });
  window.addEventListener('resize', function () { if (state.view === 'bars' && !$('tab-stats').hidden) { RSM.bdFit($('st-bars').querySelectorAll('.bd-seg')); } });

  function render() {
    if (RSM.sides().indexOf(state.side) < 0) { state.side = RSM.firstSide(); }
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
      RSM.folderTree($('st-tree'), state.side, bars, function (k) { bars.sel = k; if (phone.matches) { setFolders(false); } render(); }, folderCount);
    }
    if (folder) {
      if (!state.sel) {
        /* First view: the first series folder */
        var g = RSM.groups.filter(function (x) { return x.name === 'シリーズ別'; })[0] || RSM.groups[0];
        if (g && g.folders.length) { state.sel = 'f' + g.folders[0].id; state.open[g.id] = true; }
      }
      RSM.folderTree($('st-tree'), state.side, state, function (k) { state.sel = k; if (phone.matches) { setFolders(false); } render(); }, folderCount);
    }
    $('tab-stats').classList.toggle('folder-view', folder || isBars);
    var f = (folder || isBars) && tree.sel && RSM.findFolder(tree.sel);
    $('st-folders').innerHTML = '📁 ' + (!tree.sel ? 'フォルダを選ぶ' : f && f.folder ? esc(f.group.name) + ' / ' + RSM.wn(f.folder.name, RSM.shortMark(f.folder.name))
      : isBars && f ? esc(f.group.name) : esc(RSM.folderLabel(tree.sel))) + (tree.sel && !(isBars && f && !f.folder) ? '（' + countOf(RSM.chartsOf(tree.sel, state.side)) + '）' : '')
      + ' <span class="tw">' + (foldersOpen ? '▲' : '▼') + '</span>';
    $('st-more').classList.toggle('changed', state.locked || state.transpose[state.view] !== DEFAULT_TRANSPOSE[state.view]);
    if (isBars) {
      table = null;
      pendingCell = null;
      renderBars();
      RSM.setHash(['stats', state.side, 'bars', bars.sel, optsPart(true)]);
      return;
    }
    table = tableFor();
    $('st-caption').textContent = RSM.sideName(state.side) + ' ' + (folder
      ? (state.sel ? RSM.folderLabel(state.sel) + ': ' + countOf(RSM.chartsOf(state.sel, state.side)) + ' 譜面' : 'フォルダを選択してください')
      : VIEWS[state.view][0]);
    renderTable();
    RSM.setHash(['stats', state.side, state.view, folder ? state.sel : '', optsPart(false)]);
    openPending();
  }

  /* The view buttons: shorter on a phone */
  Array.prototype.forEach.call($('st-view').querySelectorAll('button'), function (b) { b.innerHTML = RSM.wn(VIEWS[b.dataset.v][0], VIEWS[b.dataset.v][1]); });
  var DEFAULT_TRANSPOSE = { overall: false, level: false, series: true, folder: false };

  /* The charts counted in the tree and the titles: without LOCKED / NOT DISPLAYED unless 未解禁を含める (as the
     score list's) */
  function countOf(rows) { return state.locked ? rows.length : rows.filter(RSM.unlocked).length; }
  function folderCount(f) { return countOf(RSM.chartsOf('f' + f.id, state.side)); }

  /* The options in the address, as the last part "o=" + flags joined by "." (left out when all are the defaults): lk 未解禁を含める,
     tr / nt 縦横を入れ替える on / off when not the view's default; for 帯グラフ also dj / pair / split (the colors other than クリアランプ),
     cnt 譜面数 (the length), rev 逆順. A link opens with them (the 帯グラフ ones are not remembered by the browser until changed there) */
  function optsPart(isBars) {
    var f = [];
    if (state.locked) { f.push('lk'); }
    if (isBars) {
      if (bars.color !== 'lamp') { f.push(bars.color); }
      if (bars.count) { f.push('cnt'); }
      if (bars.reverse) { f.push('rev'); }
    } else if (state.transpose[state.view] !== DEFAULT_TRANSPOSE[state.view]) {
      f.push(state.transpose[state.view] ? 'tr' : 'nt');
    }
    return f.length ? 'o=' + f.join('.') : '';
  }
  function applyOpts(text, view) {
    var f = (text || '').replace(/^o=/, '').split('.');
    function has(x) { return f.indexOf(x) >= 0; }
    state.locked = has('lk');
    if (view === 'bars') {
      bars.color = has('dj') ? 'dj' : has('pair') ? 'pair' : has('split') ? 'split' : 'lamp';
      bars.count = has('cnt');
      bars.reverse = has('rev');
    } else if (DEFAULT_TRANSPOSE.hasOwnProperty(view)) {
      state.transpose[view] = has('tr') ? true : has('nt') ? false : DEFAULT_TRANSPOSE[view];
    }
  }
  /* A phone: the two checks folded under ⚙, the folder tree under the folder's button (closed when a folder is picked) */
  $('st-more').addEventListener('click', function () { $('tab-stats').querySelector('.filters').classList.toggle('open'); });
  var FOLDERS_KEY = 'rsm.statsFolders';
  var foldersOpen = (function () { try { return RSM.load(FOLDERS_KEY) === '1'; } catch (e) { return false; } })();
  function setFolders(open) {
    foldersOpen = open;
    $('tab-stats').classList.toggle('folders-open', open);
    $('st-folders').setAttribute('aria-expanded', open ? 'true' : 'false');
    try { RSM.save(FOLDERS_KEY, open ? '1' : '0'); } catch (e) { /* only for this visit */ }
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
      try { RSM.save(CLOSED_KEY, JSON.stringify(closed)); } catch (e2) { /* only for this visit */ }
      renderTable();
      return;
    }
    var td = e.target.closest('td.num');
    if (!td || !table) { return; }
    openCell(table.rows[Number(td.dataset.r)], Number(td.dataset.c));
  });
  /* The charts of a cell in the window, with a link to it (the address with cell=<row code>.<column code>) */
  function openCell(row, ci) {
    if (!row || !row.filter || !table.columns[ci]) { return; }
    RSM.showCharts(RSM.sideName(state.side) + ' ' + table.columns[ci] + ' / ' + (row.sectionName ? row.sectionName + ': ' : '') + row.label
      + (row.shortValues ? ' ' + row.values[ci] : ''),
      table.colRows[ci].filter(row.filter), null, null, location.hash.slice(1) + '/cell=' + row.code + '.' + table.colCodes[ci]);
  }
  /* A link's cell (cell=mark3.A), opened once the table is drawn; nothing when the table has no such cell */
  function openPending() {
    var code = pendingCell;
    pendingCell = null;
    if (!code || !table) { return; }
    var p = code.split('.'), row = table.rows.filter(function (r) { return r.code === p[0]; })[0];
    if (row) { openCell(row, table.colCodes.indexOf(p.slice(1).join('.'))); }
  }
  var pendingCell = null;

  /* #stats/SP/series, #stats/DP/folder/f12 */
  RSM.tabs.stats = {
    show: function (args) {
      if (RSM.sides().indexOf(args[0]) >= 0) { state.side = args[0]; }
      state.view = ['bars', 'overall', 'level', 'series', 'folder'].indexOf(args[1]) >= 0 ? args[1] : state.view;
      /* The options (#stats/SP/series/o=lk.nt): only with an address that has the side (the tab's button keeps the ones set) */
      var opts = args.filter(function (a) { return /^o=/.test(a); })[0];
      if (args[0]) { applyOpts(opts, state.view); }
      /* A cell's chart list (#stats/SP/overall/cell=mark3.A): opened after the table is drawn */
      var cell = args.filter(function (a) { return /^cell=/.test(a); })[0];
      pendingCell = cell ? cell.slice(5) : null;
      args = args.filter(function (a) { return !/^(o|cell)=/.test(a); });
      var f = args[2] && RSM.findFolder(args[2]);
      if (f && state.view === 'bars') { bars.sel = args[2]; bars.open[f.group.id] = true; bars.opened = true; } else if (f) { state.sel = args[2]; state.open[f.group.id] = true; }
      render();
    }
  };
})();
