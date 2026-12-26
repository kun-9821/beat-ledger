/* 自己ベスト更新 tab. The data is window.RSM_PB from data/pb.js (codes; the texts are made here as on the client's tab) */
(function () {
  'use strict';
  var RSM = window.RSM, $ = RSM.$, esc = RSM.esc;
  var P = window.RSM_PB || { updates: [], lampOrder: [], lampNames: {}, bases: [], options: [] };
  var WD = ['日', '月', '火', '水', '木', '金', '土'];
  var GRADES = ['F', 'E', 'D', 'C', 'B', 'A', 'AA', 'AAA'];
  var FC = P.lampOrder.indexOf('FC');

  function N(v) { return v == null ? '-' : v; }
  function lampName(code) { return code == null ? '' : P.lampNames[code] || code; }
  /* A phone has short lamp names, so that the change shows without scrolling */
  var SHORT = { NP: 'NP', F: 'FAIL', AC: 'AC', DAN: '段位', EC: 'EC', NC: 'CL', HC: 'HC', EX: 'EXH', FC: 'FC', PFC: 'PFC' };
  /* The clear lamp texts of a PC (the clear mark style of 表示設定) */
  function lampText(code) { return RSM.markText(lampName(code)); }
  function lampTexts(r) {
    r.lb = !r.f && !r.lf && r.pl != null && rank(r.pl) !== rank(r.nl) ? lampText(r.pl) : null;
    r.lt = r.lf && !r.f ? lampText(r.pl) + ' → ' + lampText(r.nl) : lampText(r.nl);
  }
  function lampShort(code) { return code == null ? '' : SHORT[code] || lampName(code); }
  function at(a, i) { return a[i] === undefined ? null : a[i]; }
  function rank(l) { return Math.min(Math.max(0, P.lampOrder.indexOf(l)), FC); }

  /* 自己ベストを併記: the viewer's last choice, else the client's setting when exported */
  var BEST_KEY = 'rsm.pb.showBest';
  var showBest = P.showBest !== false;
  try { var saved = RSM.load(BEST_KEY); if (saved === '0' || saved === '1') { showBest = saved === '1'; } } catch (e) { /* no storage */ }
  /* The text of a field, with the best beside it when shown */
  function withBest(text, best) { return showBest && best != null ? text + '（ベスト ' + best + '）' : text; }
  /* A phone has a mark in place of （ベスト …）; a tap on it shows the best (the full name) */
  function withBestHtml(text, best, what, full) {
    if (!showBest || best == null) { return esc(text); }
    if (phone.matches) {
      return esc(text) + '<span class="bestmark" title="自己ベスト ' + esc(full != null ? full : best) + '" data-best="' +
        esc('自己ベストの' + what + ': ' + (full != null ? full : best)) + '">👑</span>';
    }
    return esc(text) + '<span class="best">（ベスト ' + esc(best) + '）</span>';
  }

  /* [local date, chart, flags, lamp before, after, DJ LEVEL before, after, EX before, after, miss before, after, basis, options, image (1),
      n of the key] — newest first; the site has no play times, the order of the rows is the order of the plays */
  /* a[15]: DOUBLE BATTLE category (index in db.js + 1); the chart is the SP chart. Left out while DB isn't shown.
     a[16]: the player's comment on the play (line breaks as \n), when there is one */
  var dbCodes = Object.keys(RSM.dbNames);
  var rows = P.updates.filter(function (a) { return !at(a, 15) || RSM.showDb; }).map(function (a, i) {
    var c = typeof a[1] === 'number' ? RSM.charts[a[1]] : null;
    var fb = c ? null : a[1];
    var r = {
      i: i, ord: P.updates.length - i, t: a[0], ti: c ? c.title : fb[0], df: c ? c.diff : fb[1], lv: c ? c.level : at(fb, 2), song: c ? c.songId : at(fb, 3),
      f: a[2] & 1, lf: a[2] & 2, gf: a[2] & 4, ef: a[2] & 8, mf: a[2] & 16,
      pl: at(a, 3), nl: at(a, 4), pg: at(a, 5), ng: at(a, 6), pex: at(a, 7), ex: at(a, 8), pm: at(a, 9), ms: at(a, 10),
      bs: P.bases[at(a, 11) || 0] || '', op: P.options[at(a, 12)] || ''
    };
    r.db = at(a, 15) ? dbCodes[a[15] - 1] || null : null;
    r.cm = at(a, 16) || '';
    r.cml = r.cm.replace(/\s*\n\s*/g, ' ');
    if (at(a, 15)) { r.df = 'DB' + r.df.charAt(2); }
    /* The chart as shown: DBA（DBR系） for DOUBLE BATTLE */
    r.dfs = r.db ? r.df + '（' + RSM.sideName(r.db) + '）' : r.df;
    r.lr = Math.min(Math.max(0, P.lampOrder.indexOf(r.nl)), FC);
    r.gi = GRADES.indexOf(r.ng);
    /* A field the play didn't update: the best it was compared with, when it differs from the play's value. Shown beside the value in gray
       when 自己ベストを併記 is checked (the first state is the client's setting when exported; the viewer's choice is remembered) */
    var bestGrade = r.ef ? r.ng : r.pg;
    lampTexts(r);
    r.lbS = r.lb != null ? lampShort(r.pl) : null;
    r.gb = !r.f && !r.gf && bestGrade != null && bestGrade !== r.ng ? bestGrade : null;
    r.eb = !r.f && !r.ef && r.pex != null && r.pex !== r.ex ? r.pex : null;
    r.mb = !r.f && !r.mf && r.pm != null && r.pm !== r.ms ? r.pm : null;
    r.gt = r.gf && !r.f ? r.pg + ' → ' + r.ng : r.gb != null ? r.ng || '-' : r.ng || '';
    r.et = r.ef && !r.f ? N(r.pex) + ' → ' + N(r.ex) + '（+' + (r.ex - (r.pex || 0)) + '）' : N(r.ex);
    r.mt = r.mf && !r.f ? (r.pm != null ? r.pm + ' → ' + r.ms + '（-' + (r.pm - r.ms) + '）' : '- → ' + r.ms) : N(r.ms);
    /* A phone has the new value first (新 ← 旧), so that it shows without scrolling */
    r.ltR = r.lf && !r.f ? lampShort(r.nl) + ' ← ' + lampShort(r.pl) : lampShort(r.nl);
    r.gtR = r.gf && !r.f ? r.ng + ' ← ' + r.pg : r.gt;
    r.etR = r.ef && !r.f ? N(r.ex) + ' ← ' + N(r.pex) + '（+' + (r.ex - (r.pex || 0)) + '）' : r.et;
    r.mtR = r.mf && !r.f ? (r.pm != null ? r.ms + ' ← ' + r.pm + '（-' + (r.pm - r.ms) + '）' : r.ms + ' ← -') : r.mt;
    var kinds = [];
    if (r.lf) { kinds.push('ランプ'); }
    if (r.gf) { kinds.push('DJレベル'); }
    if (r.ef) { kinds.push('スコア'); }
    if (r.mf) { kinds.push('ミス'); }
    r.kd = (r.f ? '初記録: ' : '') + kinds.join('・');
    r.day = r.t.slice(0, 10);
    r.dk = r.day.replace(/-/g, '');
    r.ym = r.t.slice(0, 7);
    r.y = r.t.slice(0, 4);
    /* The row in the address (#pb/2026-11/20261111_10041_SPH) and its image: date, song id, chart (_2, _3 ... for later ones of the same day) */
    r.key = r.t.replace(/\D/g, '') + '_' + (r.song || '') + '_' + r.df + (at(a, 14) ? '_' + a[14] : '');
    r.img = at(a, 13) ? 'images/' + r.key + (a[13] === 2 ? '.png' : '.jpg') : null;
    r.n = at(a, 14) || 1;
    return r;
  });

  /* The short id of an update for a link to several (#pb/sel/<id>,<id>,...): the day (from 2020-01-01), the song id and the chart in
     one number in base 36 (7 letters), and .2, .3 ... for the later ones of the same chart on the same day */
  var DIFFS = ['SPB', 'SPN', 'SPH', 'SPA', 'SPL', 'DPB', 'DPN', 'DPH', 'DPA', 'DPL', 'DBB', 'DBN', 'DBH', 'DBA', 'DBL'];
  var EPOCH = Date.UTC(2020, 0, 1);
  function shortId(r) {
    var days = Math.round((Date.UTC(Number(r.day.slice(0, 4)), Number(r.day.slice(5, 7)) - 1, Number(r.day.slice(8, 10))) - EPOCH) / 864e5);
    var d = DIFFS.indexOf(r.df), song = Number(r.song);
    if (days < 0 || d < 0 || !(song > 0)) { return r.key; }
    return ((days * 100000 + song) * 20 + d).toString(36) + (r.n > 1 ? '.' + r.n : '');
  }
  var byKey = {}, byShort = {};
  rows.forEach(function (r) { byKey[r.key] = r; byShort[shortId(r)] = r; });
  /* A token of the address: a short id, or a row's key (20261111_10041_SPH, also the first version's with the time) */
  function rowOf(token) {
    return /^\d{8}/.test(token) ? byKey[token.replace(/^(\d{8})\d{4}_/, '$1_')] : byShort[token.toLowerCase()];
  }

  var phone = window.matchMedia('(max-width: 760px)');
  var NO_IMAGE = 'この更新のリザルト画像はありません';
  function chartOf(r) { return r.song ? RSM.chartOf(r.song, r.db ? 'SP' + r.df.charAt(2) : r.df) : null; }
  var SONG = RSM.songCols(chartOf);
  var COLS = [
    { id: '#', h: '', key: function (r) { return r.ord; },
      html: function (r) { return '<span class="chk"></span><button type="button" class="link" data-i="' + r.i + '" title="この行へのリンクをコピー">🔗</button>'; } },
    { h: '画像', cls: 'c', key: function (r) { return r.img ? 1 : 0; },
      html: function (r) { return r.img ? '<button type="button" class="shot" data-i="' + r.i + '">表示</button>' : ''; } },
    { h: '曲名', cls: 'title', key: function (r) { return r.ti; }, html: function (r) { return '<span title="' + esc(r.ti) + '">' + esc(r.ti) + '</span>'; },
      td: function (r) { return r.df.charAt(2) === 'L' ? 'ct-L' : ''; } },
    SONG.artist, SONG.bpm, SONG.series,
    { h: '譜面', key: function (r) { return r.dfs; }, td: function (r) { return RSM.chartClass(r.df.charAt(2)); },
      /* A phone has DOUBLE BATTLE's chart without its category (DBA; the result screen's heading has it) */
      html: function (r) { return r.db ? '<span title="' + esc(r.dfs) + '">' + esc(phone.matches ? r.df : RSM.dbChartShort(r.df, r.db)) + '</span>' : esc(r.dfs); } },
    { h: 'Lv', cls: 'r', key: function (r) { return r.lv == null ? -1 : r.lv; }, td: function (r) { return RSM.chartClass(r.df.charAt(2)); }, html: function (r) { return esc(r.lv); } },
    { id: 'クリアランプ', h: 'クリア<span class="wide-only">ランプ</span>', key: function (r) { return r.lr; }, html: function (r) { return phone.matches ? '<span title="' + esc(r.lt) + '">' + withBestHtml(r.ltR, r.lbS, 'クリアランプ', r.lb) + '</span>' : withBestHtml(r.lt, r.lb); },
      td: function (r) { return r.lf ? 'upd lamp-' + r.nl : ''; } },
    { id: 'DJ LEVEL', h: 'DJ LV', key: function (r) { return r.gi; }, html: function (r) { return withBestHtml(phone.matches ? r.gtR : r.gt, r.gb, 'DJ LEVEL'); },
      td: function (r) { return 'grade' + (r.gf ? ' upd' : ''); } },
    { h: 'EXスコア', cls: 'r', key: function (r) { return r.ex == null ? -1 : r.ex; }, html: function (r) { return withBestHtml(phone.matches ? r.etR : r.et, r.eb, 'EXスコア'); },
      td: function (r) { return 'ex' + (r.ef ? ' upd' : ''); } },
    { h: 'ミス', cls: 'r', key: function (r) { return r.ms == null ? 1e9 : r.ms; }, html: function (r) { return withBestHtml(phone.matches ? r.mtR : r.mt, r.mb, 'ミス'); },
      td: function (r) { return 'miss' + (r.mf ? ' upd' : ''); } },
    { h: '更新内容', key: function (r) { return r.kd; }, html: function (r) { return esc(r.kd); } },
    { h: '比較元', key: function (r) { return r.bs; }, html: function (r) { return esc(r.bs); } },
    { h: 'コメント', cls: 'comment', key: function (r) { return r.cml; }, html: function (r) { return r.cm ? '<span title="' + esc(r.cm) + '">' + esc(r.cml) + '</span>' : ''; } },
    { h: 'オプション', key: function (r) { return r.op; }, html: function (r) { return esc(r.op); } },
    SONG.rate
  ];
  /* 表示設定: 🔗 and 画像 stay first (a phone hides 画像: a tap on the row shows the result); the rest as the client's (ids, required,
     off at first). A phone shows at first the song, the chart, Lv, the lamp, DJ LEVEL, EX, the miss count and the comment */
  var FIXED = COLS.slice(0, 2), LIST = COLS.slice(2);
  var SET = RSM.colSet('pb', '自己ベスト更新', {
    table: $('pb-list'),
    ids: function () { return LIST.map(RSM.colId); },
    required: ['曲名', '譜面', 'Lv', 'クリアランプ', 'DJ LEVEL', 'EXスコア'],
    off: ['アーティスト', 'BPM', '登場作品', '比較元', 'クリアレート'],
    phone: ['曲名', '譜面', 'Lv', 'クリアランプ', 'DJ LEVEL', 'EXスコア', 'ミス', 'コメント'],
    options: [RSM.markOption],
    onChange: function () { rows.forEach(lampTexts); if (!$('tab-pb').hidden) { render(); } }
  });
  /* The columns drawn now */
  var cols = COLS;
  function sortCol() { var i = RSM.colIndex(cols, state.sortId); return cols[i < 0 ? 0 : i]; }

  /* target: the key of the row picked (clicked, or given in the address), shown highlighted; or of a day (20261111): its rows */
  /* sel: the keys of the rows chosen (Ctrl+click, or a tap in 選択 mode), kept across the periods; view: the rows of a link to several
     (#pb/sel/...), shown instead of the filtered ones, with the result screen beside the list */
  /* sel: key → the order it was chosen in (1, 2, ...): the link lists the rows in that order. linkOrder: the view shows the rows in the
     order of the link (until a column is sorted) */
  var state = { period: '', sortId: '#', desc: true, open: {}, target: '', sel: {}, anchor: null, picking: false, view: null, viewIds: '', missing: 0, linkOrder: true };
  var selSeq = 0;
  var shown = [];

  $('pb-baseline').textContent = P.baseline ? '基準: ' + P.baseline + ' 時点のスコア' : '基準なし（記録より前の自己ベストは不明）';

  function filtered() {
    if (state.view) { return state.view.slice(); }
    var side = $('pb-side').value, text = $('pb-search').value.trim().toLowerCase();
    var kl = $('pb-kLamp').checked, kg = $('pb-kGrade').checked, ke = $('pb-kEx').checked, km = $('pb-kMiss').checked, kf = $('pb-kFirst').checked;
    return rows.filter(function (r) {
      return (kf || !r.f)
        && ((kl && r.lf) || (kg && r.gf) || (ke && r.ef) || (km && r.mf))
        && (!side || (side === 'DB' ? r.db : !r.db && r.df.indexOf(side) === 0))
        && (!text || r.ti.toLowerCase().indexOf(text) >= 0 || r.cm.toLowerCase().indexOf(text) >= 0);
    });
  }

  function inPeriod(r) {
    if (state.view) { return true; }
    var p = state.period;
    return !p || (p.length === 4 ? r.y === p : r.ym === p);
  }

  /* Year / month tree with the counts */
  function renderTree(list) {
    var years = {}, order = [];
    list.forEach(function (r) {
      if (!years[r.y]) { years[r.y] = { n: 0, months: {} }; order.push(r.y); }
      years[r.y].n++;
      years[r.y].months[r.ym] = (years[r.y].months[r.ym] || 0) + 1;
    });
    order.sort().reverse();
    if (state.period && !order.some(function (y) { return y === state.period || years[y].months[state.period]; })) { state.period = ''; }
    if (Object.keys(state.open).length === 0 && order.length > 0) { state.open[order[0]] = true; }
    function pick(key, label, n) {
      return '<button type="button" class="pick' + (state.period === key ? ' sel' : '') + '" data-p="' + key + '">' + esc(label) + '（' + n + '）</button>';
    }
    var h = '<ul><li><div class="node"><span class="tw leaf"></span>' + pick('', 'すべて', list.length) + '</div><ul>';
    order.forEach(function (y) {
      var open = !!state.open[y];
      h += '<li><div class="node"><button type="button" class="tw" data-y="' + y + '">' + (open ? '▼' : '▶') + '</button>'
        + pick(y, y + '年', years[y].n) + '</div>';
      if (open) {
        h += '<ul>';
        Object.keys(years[y].months).sort().reverse().forEach(function (ym) {
          h += '<li><div class="node"><span class="tw leaf"></span>' + pick(ym, Number(ym.slice(5)) + '月', years[y].months[ym]) + '</div></li>';
        });
        h += '</ul>';
      }
      h += '</li>';
    });
    $('pb-tree').innerHTML = h + '</ul></li></ul>';
    /* The same periods as a pull-down for narrow screens */
    var o = '<option value="">すべて（' + list.length + '）</option>';
    order.forEach(function (y) {
      o += '<option value="' + y + '">' + y + '年（' + years[y].n + '）</option>';
      Object.keys(years[y].months).sort().reverse().forEach(function (ym) {
        o += '<option value="' + ym + '">　' + y + '年' + Number(ym.slice(5)) + '月（' + years[y].months[ym] + '）</option>';
      });
    });
    $('pb-period').innerHTML = o;
    $('pb-period').value = state.period;
    /* The folded filters' button tells how many differ from the defaults */
    var n = ($('pb-search').value.trim() ? 1 : 0) + ($('pb-kFirst').checked ? 1 : 0)
      + ['pb-kLamp', 'pb-kGrade', 'pb-kEx', 'pb-kMiss'].filter(function (id) { return !$(id).checked; }).length;
    var open = $('pb-more').getAttribute('aria-expanded') === 'true';
    $('pb-more').textContent = '絞り込み' + (n ? '（' + n + '）' : '') + (open ? ' ▲' : ' ▼');
    $('pb-more').classList.toggle('changed', n > 0);
  }

  function renderHead() {
    var byLink = state.view && state.linkOrder;
    cols = FIXED.concat(SET.shown(LIST));
    var sorted = sortCol();
    $('pb-list').tHead.innerHTML = '<tr>' + cols.map(function (c, i) {
      var arrow = !byLink && c === sorted ? ' <span class="arrow">' + (state.desc ? '▼' : '▲') + '</span>' : '';
      return '<th data-c="' + i + '"' + (c.cls === 'r' || c.cls === 'c' ? ' class="' + c.cls + '"' : '') + (i >= FIXED.length ? ' draggable="true"' : '')
        + '>' + c.h + arrow + '</th>';
    }).join('') + '</tr>';
    $('pb-list').colsShown = cols;
  }

  function count(list, flag) {
    var n = 0;
    list.forEach(function (r) { if (r[flag]) { n++; } });
    return n;
  }

  /* The updates of the selected period, grouped by day (newest first), sorted by the column within a day. A link to several shows its rows
     in the order of the link (the order they were chosen in), a day's heading over each run of rows of one day, until a column is sorted */
  function renderList(list) {
    var rowsIn = list.filter(inPeriod);
    var col = sortCol(), dir = state.desc ? -1 : 1;
    var groups = [], days = {};
    if (state.view && state.linkOrder) {
      rowsIn.forEach(function (r) {
        var last = groups[groups.length - 1];
        if (last && last.d === r.day) { last.g.push(r); } else { groups.push({ d: r.day, g: [r] }); }
        days[r.day] = 1;
      });
    } else {
      rowsIn.forEach(function (r) {
        if (!days[r.day]) { days[r.day] = { d: r.day, g: [] }; groups.push(days[r.day]); }
        days[r.day].g.push(r);
      });
      groups.sort(function (a, b) { return a.d < b.d ? 1 : a.d > b.d ? -1 : 0; });
      groups.forEach(function (x) {
        x.g.sort(function (a, b) {
          var p = col.key(a), q = col.key(b);
          var c = p < q ? -1 : p > q ? 1 : 0;
          if (c === 0) { c = a.ord - b.ord; }
          return c * dir;
        });
      });
    }
    shown = [];
    var h = '';
    groups.forEach(function (x) {
      var d = x.d, g = x.g;
      var parts = [], n;
      if ((n = count(g, 'lf'))) { parts.push('ランプ ' + n); }
      if ((n = count(g, 'gf'))) { parts.push('DJレベル ' + n); }
      if ((n = count(g, 'ef'))) { parts.push('スコア ' + n); }
      if ((n = count(g, 'mf'))) { parts.push('ミス ' + n); }
      var date = new Date(Number(d.slice(0, 4)), Number(d.slice(5, 7)) - 1, Number(d.slice(8, 10)));
      var dk = d.replace(/-/g, '');
      h += '<tr class="day' + (dk === state.target ? ' target-day' : '') + '" data-d="' + dk + '"><td colspan="' + cols.length + '">'
        + (state.view ? '' : '<button type="button" class="link" title="この日の更新へのリンクをコピー">🔗</button> ')
        + d.replace(/-/g, '/') + '（' + WD[date.getDay()] + '）　' + g.length + ' 譜面　' + parts.join(' / ') + '</td></tr>';
      g.forEach(function (r) {
        shown.push(r);
        h += '<tr data-i="' + r.i + '"' + rowClass(r) + '>' + cols.map(function (c) {
          var cls = [c.cls || '', c.td ? c.td(r) : ''].join(' ').trim();
          return '<td' + (cls ? ' class="' + cls + '"' : '') + '>' + c.html(r) + '</td>';
        }).join('') + '</tr>';
      });
    });
    $('pb-list').tBodies[0].innerHTML = h;
    markOrder();
    $('pb-empty').hidden = rowsIn.length > 0;
    var charts = {};
    rowsIn.forEach(function (r) { charts[r.ti + '\t' + r.df] = 1; });
    $('pb-summary').textContent = rowsIn.length + ' 件（' + Object.keys(charts).length + ' 譜面・' + Object.keys(days).length + ' 日）'
      + '　ランプ ' + count(rowsIn, 'lf') + '・DJレベル ' + count(rowsIn, 'gf') + '・スコア ' + count(rowsIn, 'ef') + '・ミス ' + count(rowsIn, 'mf')
      + '　比較元: ゲーム＝プレー直前のゲームの自己ベスト／基準＝取り込んだ基準のスコア／履歴＝それまでのプレー';
  }

  /* Turning a phone (or resizing a window) across the width: the arrows turn */
  function onPhoneChange() { if (!$('tab-pb').hidden) { render(); } }
  if (phone.addEventListener) { phone.addEventListener('change', onPhoneChange); } else if (phone.addListener) { phone.addListener(onPhoneChange); }

  function render() {
    var list = filtered();
    renderTree(list);
    renderHead();
    renderList(list);
    RSM.setHash(hashParts());
  }

  /* The address: the period and the row or day picked, or the link to several being shown */
  function hashParts() { return state.view ? ['pb', 'sel', state.viewIds] : ['pb', state.period, state.target]; }

  function rowClass(r) {
    var c = [r.key === state.target ? 'target' : r.dk === state.target ? 'target-day' : '', !state.view && state.sel[r.key] ? 'chosen' : ''].join(' ').trim();
    return c ? ' class="' + c + '"' : '';
  }

  /* Picks a row or a day (key: the row's key, or the day's 20261111; '' for none): highlighted, and in the address so the
     address bar has the link to it */
  function pick(key) {
    state.target = key;
    Array.prototype.forEach.call($('pb-list').tBodies[0].rows, function (tr) {
      var r = tr.dataset.i ? rows[Number(tr.dataset.i)] : null;
      tr.classList.toggle('target', !!r && !!key && r.key === key);
      tr.classList.toggle('target-day', !!key && (r ? r.dk : tr.dataset.d) === key);
    });
    RSM.setHash(hashParts());
  }

  /* Choosing several rows for one link: Ctrl+click (Shift+click: the rows between), or a tap in 選択 mode */
  function selKeys() {
    return rows.filter(function (r) { return state.sel[r.key]; })
      .sort(function (a, b) { return state.sel[a.key] - state.sel[b.key]; }).map(function (r) { return r.key; });
  }
  /* Several at once (Shift+click, a day's heading): in the order shown */
  function choose(list, on) {
    list.forEach(function (r) {
      if (!on) { delete state.sel[r.key]; } else if (!state.sel[r.key]) { state.sel[r.key] = ++selSeq; }
    });
    Array.prototype.forEach.call($('pb-list').tBodies[0].rows, function (tr) {
      if (tr.dataset.i) { tr.classList.toggle('chosen', !!state.sel[rows[Number(tr.dataset.i)].key]); }
    });
    markOrder();
    updateSelBar();
  }
  /* While choosing: the place of each chosen row in the link (1, 2, ...) over its 🔗 cell; none in the view of several */
  function markOrder() {
    var rank = {};
    if (!state.view) { selKeys().forEach(function (k, n) { rank[k] = n + 1; }); }
    Array.prototype.forEach.call($('pb-list').tBodies[0].rows, function (tr) {
      if (!tr.dataset.i) { return; }
      var td = tr.cells[0], n = rank[rows[Number(tr.dataset.i)].key];
      if (n) { td.setAttribute('data-n', n); } else { td.removeAttribute('data-n'); }
    });
  }
  function toggleRow(r, range) {
    var a = range && state.anchor ? shown.indexOf(state.anchor) : -1, b = shown.indexOf(r);
    if (a >= 0 && b >= 0) {
      choose(shown.slice(Math.min(a, b), Math.max(a, b) + 1), true);
    } else {
      choose([r], !state.sel[r.key]);
    }
    state.anchor = r;
  }
  function updateSelBar() {
    var n = selKeys().length;
    $('pb-selbar').hidden = n === 0;
    $('pb-selcount').textContent = n + ' 件選択中';
    $('tab-pb').classList.toggle('selecting', n > 0);
  }
  /* The link to the rows chosen, in the order they were chosen (the view shows them in that order) */
  function selLink(keys) {
    return location.href.split('#')[0] + '#pb/sel/' + keys.map(function (k) { return shortId(byKey[k]); }).join(',');
  }
  function copySelLink(keys) {
    copyText(selLink(keys), function (ok) {
      toast(ok ? keys.length + ' 件へのリンクをコピーしました' : 'コピーできませんでした');
    });
  }

  /* The link to a row or a day: this page with #pb/<month>/<row or day> */
  function linkOf(ym, key) { return location.href.split('#')[0] + '#pb/' + ym + '/' + key; }

  var toastTimer;
  function toast(text) {
    $('toast').textContent = text;
    $('toast').hidden = false;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(function () { $('toast').hidden = true; }, 2500);
  }

  RSM.toast = function (text) { toast(text); };
  RSM.copyText = function (text, done) { copyText(text, done); };

  function copyText(text, done) {
    function fallback() {
      var ta = document.createElement('textarea');
      ta.value = text;
      ta.style.position = 'fixed';
      ta.style.opacity = '0';
      document.body.appendChild(ta);
      ta.select();
      var ok = false;
      try { ok = document.execCommand('copy'); } catch (e) { /* not allowed */ }
      document.body.removeChild(ta);
      done(ok);
    }
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text).then(function () { done(true); }, fallback);
    } else {
      fallback();
    }
  }

  /* Makes a row visible whatever the filters were: the month, both play sides, no search, and its kind of update */
  function reveal(r) {
    state.period = r.ym;
    state.open[r.y] = true;
    $('pb-side').value = '';
    $('pb-search').value = '';
    if (r.f) { $('pb-kFirst').checked = true; }
    var kinds = [['pb-kLamp', r.lf], ['pb-kGrade', r.gf], ['pb-kEx', r.ef], ['pb-kMiss', r.mf]];
    if (!kinds.some(function (k) { return k[1] && $(k[0]).checked; })) {
      kinds.forEach(function (k) { if (k[1]) { $(k[0]).checked = true; } });
    }
  }

  $('pb-tree').addEventListener('click', function (e) {
    var t = e.target.closest('button');
    if (!t) { return; }
    if (t.dataset.y) {
      state.open[t.dataset.y] = !state.open[t.dataset.y];
      renderTree(filtered());
    } else if (t.dataset.p !== undefined) {
      state.period = t.dataset.p;
      state.target = '';
      render();
    }
  });
  $('pb-period').addEventListener('change', function () {
    state.period = this.value;
    if (state.period) { state.open[state.period.slice(0, 4)] = true; }
    state.target = '';
    render();
  });
  $('pb-more').addEventListener('click', function () {
    var open = this.getAttribute('aria-expanded') !== 'true';
    this.setAttribute('aria-expanded', open ? 'true' : 'false');
    this.closest('.filters').classList.toggle('open', open);
    renderTree(filtered());
  });
  $('pb-list').tHead.addEventListener('click', function (e) {
    var th = e.target.closest('th');
    if (!th) { return; }
    var c = Number(th.dataset.c);
    /* The link's own order first: the first click sorts by the column as usual */
    var byLink = state.view && state.linkOrder;
    if (state.view) { state.linkOrder = false; }
    var id = RSM.colId(cols[c]);
    state.desc = !byLink && sortCol() === cols[c] ? !state.desc : c === 0;
    state.sortId = id;
    renderHead();
    renderList(filtered());
  });
  ['pb-side', 'pb-kLamp', 'pb-kGrade', 'pb-kEx', 'pb-kMiss', 'pb-kFirst'].forEach(function (id) { $(id).addEventListener('change', render); });
  $('pb-search').addEventListener('input', render);
  $('pb-showBest').checked = showBest;
  $('pb-showBest').addEventListener('change', function () {
    showBest = this.checked;
    try { RSM.save(BEST_KEY, showBest ? '1' : '0'); } catch (e) { /* only for this visit */ }
    renderList(filtered());
  });

  /* Result screen images: the shown rows that have one, in the order shown. In the view of several, the viewer is docked beside the list
     (above it on a phone) instead of covering the page */
  var lb = { list: [], pos: 0 };
  var lbHome = $('lightbox').parentNode, lbAfter = $('lightbox').nextSibling;
  function docked() { return $('lightbox').classList.contains('docked'); }
  function dock(on) {
    var el = $('lightbox');
    if (on === docked()) { return; }
    el.classList.toggle('docked', on);
    if (on) {
      /* The bar between the list and the viewer, dragged to size them */
      var body = $('tab-pb').querySelector('.body');
      body.appendChild($('pb-split'));
      body.appendChild(el);
      applySize();
    } else {
      lbHome.insertBefore(el, lbAfter);
      el.style.flexBasis = '';
    }
    showSplit();
  }
  function showSplit() { $('pb-split').classList.toggle('on', docked() && !$('lightbox').hidden); }
  /* The image viewer is shared with the プレー履歴 tab: its buttons and keys go to the tab that opened it (RSM.viewer) */
  var pbViewer = { move: move, close: closeImage };
  RSM.viewer = pbViewer;
  function openImage(i) {
    RSM.viewer = pbViewer;
    lb.list = shown.filter(function (r) { return r.img; });
    lb.pos = Math.max(0, lb.list.findIndex(function (r) { return r.i === i; }));
    $('lightbox').hidden = false;
    showSplit();
    showImage();
  }
  function showImage() {
    var r = lb.list[lb.pos];
    if (!r) { return; }
    $('lbImg').src = r.img;
    $('lbImg').alt = r.ti + ' [' + r.dfs + ']';
    $('lbTitle').textContent = r.ti + ' [' + r.dfs + ']';
    $('lbSummary').innerHTML = summaryHtml(r);
    $('lbComment').textContent = r.cm;
    $('lbComment').hidden = !r.cm;
    $('lbCaption').textContent = r.t.replace(/-/g, '/') + '　' + RSM.EX + ' ' + withBest(r.et, r.eb) + '　(' + (lb.pos + 1) + '/' + lb.list.length + ')';
    $('lbPrev').disabled = lb.pos === 0;
    $('lbNext').disabled = lb.pos >= lb.list.length - 1;
    /* The row behind follows the image shown (highlighted, and the address is the link to it) */
    pick(r.key);
    if (docked()) {
      var tr = $('pb-list').querySelector('tr.target');
      if (tr) { tr.scrollIntoView({ block: 'nearest' }); }
    }
  }
  /* What the play updated, in short: CLEAR → HARD CLEAR , AA → AAA (the lamp in its color); a first record: what it set */
  function summaryHtml(r) {
    var lamp = '<span class="lb-lamp" style="background: var(--lamp-' + esc(r.nl) + ', #ddd)">' + esc(lampName(r.nl)) + '</span>';
    var parts = [];
    if (r.f) {
      if (r.nl != null) { parts.push(lamp); }
      if (r.ng) { parts.push(esc(r.ng)); }
      if (r.ex != null) { parts.push(RSM.EX + ' ' + r.ex); }
      return '初記録　' + join(parts);
    }
    if (r.lf) { parts.push(esc(lampName(r.pl)) + ' → ' + lamp); }
    if (r.gf) { parts.push(esc(r.pg) + ' → ' + esc(r.ng)); }
    if (r.ef) { parts.push(RSM.EX + ' ' + N(r.pex) + ' → ' + r.ex + '（+' + (r.ex - (r.pex || 0)) + '）'); }
    if (r.mf) { parts.push('ミス ' + (r.pm != null ? r.pm + ' → ' + r.ms + '（-' + (r.pm - r.ms) + '）' : '- → ' + r.ms)); }
    return join(parts);
  }
  /* Each part on one line (a phone wraps between them) */
  function join(parts) { return parts.map(function (p) { return '<span class="lb-part">' + p + '</span>'; }).join(' , '); }
  function move(d) {
    var p = lb.pos + d;
    if (p >= 0 && p < lb.list.length) { lb.pos = p; showImage(); }
  }
  function closeImage() {
    $('lightbox').hidden = true;
    $('lbImg').removeAttribute('src');
    showSplit();
  }
  $('pb-list').tBodies[0].addEventListener('click', function (e) {
    var b = e.target.closest('.shot');
    if (b) { openImage(Number(b.dataset.i)); return; }
    var bm = e.target.closest('.bestmark');
    if (bm) { toast(bm.dataset.best); return; }
    var day = e.target.closest('tr[data-d]');
    if (day && !state.view && (e.ctrlKey || e.metaKey || state.picking) && !e.target.closest('.link')) {
      /* The day's heading: all its rows chosen, or none when they all were */
      var ofDay = shown.filter(function (x) { return x.dk === day.dataset.d; });
      choose(ofDay, !ofDay.every(function (x) { return state.sel[x.key]; }));
      return;
    }
    if (day && state.view) { return; }
    if (day) {
      var dk = day.dataset.d, label = dk.slice(0, 4) + '/' + dk.slice(4, 6) + '/' + dk.slice(6);
      if (e.target.closest('.link')) {
        pick(dk);
        copyText(linkOf(dk.slice(0, 4) + '-' + dk.slice(4, 6), dk), function (ok) {
          toast(ok ? 'リンクをコピーしました: ' + label + ' の更新' : 'コピーできませんでした。アドレス欄の URL がこの日へのリンクです');
        });
      } else if (!window.getSelection().toString()) {
        pick(state.target === dk ? '' : dk);
      }
      return;
    }
    var tr = e.target.closest('tr[data-i]');
    if (!tr) { return; }
    var r = rows[Number(tr.dataset.i)];
    if (!state.view && (e.ctrlKey || e.metaKey || e.shiftKey || state.picking) && !e.target.closest('.link')) {
      toggleRow(r, e.shiftKey);
      return;
    }
    if (state.view && !window.getSelection().toString()) {
      /* The view of several: a row shows its result screen beside the list */
      if (r.img) { openImage(r.i); } else { pick(r.key); if (phone.matches) { toast(NO_IMAGE); } }
      return;
    }
    if (e.target.closest('.link')) {
      pick(r.key);
      copyText(linkOf(r.ym, r.key), function (ok) {
        toast(ok ? 'リンクをコピーしました: ' + r.ti + ' [' + r.dfs + ']' : 'コピーできませんでした。アドレス欄の URL がこの行へのリンクです');
      });
    } else if (phone.matches) {
      /* A phone has no 表示 column: a tap on the row shows its result screen (and picks the row), or says there is none */
      if (r.img) { openImage(r.i); } else { pick(r.key); toast(NO_IMAGE); }
    } else if (!window.getSelection().toString()) {
      /* A click (not selecting text) picks the row, or unpicks it */
      pick(state.target === r.key ? '' : r.key);
    }
  });
  $('lbPrev').addEventListener('click', function () { RSM.viewer.move(-1); });
  $('lbNext').addEventListener('click', function () { RSM.viewer.move(1); });
  $('lbClose').addEventListener('click', function () { RSM.viewer.close(); });
  $('lightbox').addEventListener('click', function (e) {
    if (!docked() && (e.target === this || e.target.classList.contains('lb-image'))) { RSM.viewer.close(); }
  });
  /* Shift+click chooses rows: no text selection then */
  $('pb-list').tBodies[0].addEventListener('mousedown', function (e) { if (e.shiftKey) { e.preventDefault(); } });
  $('pb-pickmode').addEventListener('click', function () {
    state.picking = !state.picking;
    this.classList.toggle('on', state.picking);
    $('tab-pb').classList.toggle('picking', state.picking);
  });
  $('pb-selcopy').addEventListener('click', function () { copySelLink(selKeys()); });
  $('pb-selshow').addEventListener('click', function () {
    location.hash = '#' + hashOf(selKeys());
  });
  $('pb-selclear').addEventListener('click', function () { state.anchor = null; choose(rows, false); });
  $('pb-viewcopy').addEventListener('click', function () {
    copyText(location.href.split('#')[0] + '#pb/sel/' + state.viewIds, function (ok) {
      toast(ok ? state.view.length + ' 件へのリンクをコピーしました' : 'コピーできませんでした。アドレス欄の URL がこの表示へのリンクです');
    });
  });
  $('pb-viewexit').addEventListener('click', function () { location.hash = '#pb'; });
  /* The view of several: the list above the result screen (the default), or side by side; the share of the viewer set by dragging the bar
     between them. The viewer's choices are remembered (rsm.pb.layout: stack / side, rsm.pb.size.<layout>: the viewer's share) */
  var LAYOUT_KEY = 'rsm.pb.layout';
  function stacked() { return $('tab-pb').classList.contains('stack'); }
  function setStack(on) {
    $('tab-pb').classList.toggle('stack', on);
    $('pb-layout').textContent = on ? '左右に並べる' : '上下に並べる';
    applySize();
  }
  function wide() { return window.matchMedia('(min-width: 761px)').matches; }
  /* The viewer's share of the list's area (0.15 to 0.85), on a wide screen only (a phone has the viewer above, sized by itself) */
  function sizeKey() { return 'rsm.pb.size.' + (stacked() ? 'stack' : 'side'); }
  function applySize() {
    var share = null;
    try { share = Number(RSM.load(sizeKey())) || null; } catch (e) { /* no storage */ }
    $('lightbox').style.flexBasis = docked() && wide() && share ? (share * 100).toFixed(1) + '%' : '';
  }
  var savedLayout = null;
  try { savedLayout = RSM.load(LAYOUT_KEY); } catch (e) { /* no storage */ }
  setStack(savedLayout !== 'side');
  $('pb-layout').addEventListener('click', function () {
    setStack(!stacked());
    try { RSM.save(LAYOUT_KEY, stacked() ? 'stack' : 'side'); } catch (e) { /* only for this visit */ }
    var tr = $('pb-list').querySelector('tr.target');
    if (tr) { tr.scrollIntoView({ block: 'nearest' }); }
  });
  window.addEventListener('resize', applySize);
  (function () {
    var split = $('pb-split'), dragging = false;
    split.addEventListener('pointerdown', function (e) {
      dragging = true;
      split.setPointerCapture(e.pointerId);
      split.classList.add('drag');
      e.preventDefault();
    });
    split.addEventListener('pointermove', function (e) {
      if (!dragging) { return; }
      var rect = split.parentNode.getBoundingClientRect();
      var share = stacked() ? (rect.bottom - e.clientY) / rect.height : (rect.right - e.clientX) / rect.width;
      share = Math.min(0.85, Math.max(0.15, share));
      $('lightbox').style.flexBasis = (share * 100).toFixed(1) + '%';
      try { RSM.save(sizeKey(), share.toFixed(3)); } catch (err) { /* only for this visit */ }
    });
    function end() { dragging = false; split.classList.remove('drag'); }
    split.addEventListener('pointerup', end);
    split.addEventListener('pointercancel', end);
    /* A double click puts the bar back in the middle */
    split.addEventListener('dblclick', function () {
      try { RSM.remove(sizeKey()); } catch (e) { /* no storage */ }
      applySize();
    });
  })();
  function hashOf(keys) { return 'pb/sel/' + keys.map(function (k) { return shortId(byKey[k]); }).join(','); }

  /* The view of several (#pb/sel/<id>,...): only those rows, every filter off, the first result screen beside the list */
  function enterView(ids) {
    var seen = {}, list = [], missing = 0;
    ids.split(',').filter(Boolean).forEach(function (t) {
      var r = rowOf(t.trim());
      if (!r) { missing++; } else if (!seen[r.key]) { seen[r.key] = true; list.push(r); }
    });
    state.view = list;
    state.viewIds = list.map(shortId).join(',');
    state.linkOrder = true;
    state.missing = missing;
    state.target = '';
    /* The choice made before stays for when going back (its bar is hidden meanwhile) */
    $('tab-pb').classList.add('viewing');
    $('pb-viewbar').hidden = false;
    /* A phone has the short words, so that the band is one line */
    $('pb-viewtext').innerHTML = '<span class="wide-only">選んだ ' + list.length + ' 件を表示中' + (missing ? '（見つからない ' + missing + ' 件）' : '') + '</span>' +
      '<span class="narrow-only">選択 ' + list.length + ' 件' + (missing ? '（不明 ' + missing + '）' : '') + '</span>';
    dock(true);
    render();
    updateSelBar();
    var first = shown.filter(function (x) { return x.img; })[0];
    if (first) { openImage(first.i); } else { closeImage(); }
  }
  function leaveView() {
    state.view = null;
    state.viewIds = '';
    $('tab-pb').classList.remove('viewing');
    $('pb-viewbar').hidden = true;
    closeImage();
    dock(false);
  }

  document.addEventListener('keydown', function (e) {
    if ($('lightbox').hidden) { return; }
    /* Docked in a tab that is hidden (自己ベスト更新 or プレー履歴): not shown */
    if (docked() && $('lightbox').closest('.tab') && $('lightbox').closest('.tab').hidden) { return; }
    if (e.key === 'Escape') { RSM.viewer.close(); }
    else if (e.key === 'ArrowLeft') { RSM.viewer.move(-1); }
    else if (e.key === 'ArrowRight') { RSM.viewer.move(1); }
  });

  /* #pb/2026-11, #pb/2026-11/20261111_10041_SPH (a row: shown highlighted in the middle of the list; also without the month),
     #pb/2026-11/20261111 (a day: its rows highlighted, the day at the top) */
  RSM.tabs.pb = {
    /* Another tab: the view of several gives the image viewer back (shown over the page again), and an image open is closed */
    hide: function () {
      if (state.view) { leaveView(); } else if (!$('lightbox').hidden && RSM.viewer === pbViewer) { closeImage(); }
    },
    show: function (args) {
      if (args[0] === 'sel') { enterView(args[1] || ''); return; }
      if (state.view) { leaveView(); }
      /* A row or a day without its month (#pb/20261217_12008_DPL, #pb/20261217): the month from the date */
      if (/^\d{8}(\d{4})?(_|$)/.test(args[0] || '')) { args = [args[0].slice(0, 4) + '-' + args[0].slice(4, 6), args[0]]; }
      /* No period in the address (the tab button): keep the one selected before */
      var p = args[0] || '';
      if (/^\d{4}(-\d{2})?$/.test(p)) {
        state.period = p;
        state.open[p.slice(0, 4)] = true;
        state.target = '';
      }
      /* A link of the first version had the time (202611121206_10041_SPH): the first update of that chart on that day */
      var key = (args[1] || '').replace(/^(\d{8})\d{4}_/, '$1_');
      var r = key ? rows.filter(function (x) { return x.key === key; })[0] : null;
      var dayRows = /^\d{8}$/.test(key) ? rows.filter(function (x) { return x.dk === key; }) : [];
      if (r || dayRows.length) {
        /* A link opens with the filters as the page starts (every kind, no first records); reveal turns on what the row needs */
        ['pb-kLamp', 'pb-kGrade', 'pb-kEx', 'pb-kMiss'].forEach(function (id) { $(id).checked = true; });
        $('pb-kFirst').checked = false;
      }
      if (r) {
        reveal(r);
        state.target = r.key;
      } else if (dayRows.length) {
        /* A day: its updates other than the first records (as the page opens: 初記録も含める stays off), all of them when
           the day has only first records */
        var updates = dayRows.filter(function (x) { return !x.f; });
        (updates.length ? updates : dayRows).forEach(reveal);
        state.target = key;
      }
      render();
      var tr = r ? $('pb-list').querySelector('tr.target') : dayRows.length ? $('pb-list').querySelector('tr.day.target-day') : null;
      if (tr) {
        tr.scrollIntoView({ block: r ? 'center' : 'start' });
        if (!r) {
          /* The day's heading below the table's sticky header */
          var sc = tr.parentNode;
          while (sc && sc !== document.body && sc.scrollHeight <= sc.clientHeight) { sc = sc.parentNode; }
          if (sc) { sc.scrollTop -= $('pb-list').tHead.offsetHeight; }
        }
      }
      /* A link to one update opens its result screen image at once (the row stays highlighted behind it) */
      if (r && r.img && shown.indexOf(r) >= 0) { openImage(r.i); }
    }
  };
})();
