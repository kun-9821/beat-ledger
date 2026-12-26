/* プレー履歴 tab (when the export has it: data/plays.js, window.RSM_PLAYS; null when not exported, then the tab isn't shown).
   Every play of the player, newest first, by day (the site has no play times: within a day the newest first, by the order of the plays).
   Like 自己ベスト更新: a link to a play or a day (🔗), and a link to the plays chosen (Ctrl / Shift+click, 選択 on a phone) shown with
   their result screens beside the list. A chart's plays only with #plays/chart/<chart index> (the score list's double click) */
(function () {
  'use strict';
  var RSM = window.RSM, $ = RSM.$, esc = RSM.esc;
  var P = window.RSM_PLAYS;
  if (!P) {
    $('tab-plays').remove();
    var b = $('tabs').querySelector('[data-tab="plays"]');
    if (b) { b.remove(); }
    return;
  }
  var WD = ['日', '月', '火', '水', '木', '金', '土'];
  var GRADES = ['F', 'E', 'D', 'C', 'B', 'A', 'AA', 'AAA'];
  var LAMPS = ['NP', 'F', 'AC', 'EC', 'NC', 'HC', 'EX', 'FC', 'PFC'];
  var SHORT = { NP: 'NP', F: 'FAIL', AC: 'AC', EC: 'EC', NC: 'CL', HC: 'HC', EX: 'EXH', FC: 'FC', PFC: 'PFC' };
  /* Rows shown at once at most (a long period has thousands of plays); the rest after 「残りも表示」 */
  var LIMIT = 2000;
  function at(a, i) { return a[i] === undefined ? null : a[i]; }
  function N(v) { return v == null ? '' : v; }
  function lampName(code) { return code == null ? '' : P.lampNames[code] || code; }

  /* [local date, chart, lamp, DJ LEVEL, EX, miss, PG, GR, GD, BAD, POOR, CB, FAST, SLOW, gauge %, options, end, where it ended, image,
      n of the 自己ベスト更新 row's key, DOUBLE BATTLE category (index in db.js + 1; the chart is the SP chart), comment] */
  var dbCodes = Object.keys(RSM.dbNames);
  var rows = P.plays.filter(function (a) { return !at(a, 20) || RSM.showDb; }).map(function (a, i) {
    var c = typeof a[1] === 'number' ? RSM.charts[a[1]] : null;
    var fb = c ? null : a[1];
    var r = {
      i: i, ord: P.plays.length - i, t: a[0], chart: c ? c.i : -1, ti: c ? c.title : fb[0], df: c ? c.diff : fb[1], lv: c ? c.level : at(fb, 2),
      song: c ? c.songId : at(fb, 3), lamp: at(a, 2), dl: at(a, 3), ex: at(a, 4), ms: at(a, 5),
      pg: at(a, 6), gr: at(a, 7), gd: at(a, 8), bd: at(a, 9), pr: at(a, 10), cb: at(a, 11), fast: at(a, 12), slow: at(a, 13), gauge: at(a, 14),
      op: P.options[at(a, 15)] || '', end: P.ends[at(a, 16) || 0] || '', endAt: at(a, 17) || '', pbn: at(a, 19), cm: at(a, 21) || ''
    };
    r.img = at(a, 18) ? 'images/' + a[18] : null;
    r.db = at(a, 20) ? dbCodes[a[20] - 1] || null : null;
    if (r.db) { r.df = 'DB' + r.df.charAt(2); }
    r.dfs = r.db ? r.df + '（' + RSM.sideName(r.db) + '）' : r.df;
    r.cml = r.cm.replace(/\s*\n\s*/g, ' ');
    r.day = r.t.slice(0, 10);
    r.dk = r.day.replace(/-/g, '');
    r.ym = r.t.slice(0, 7);
    r.y = r.t.slice(0, 4);
    /* The 自己ベスト更新 row of the play (its key as pb.js makes it) */
    r.pbKey = r.pbn ? r.dk + '_' + (r.song || '') + '_' + r.df + (r.pbn > 1 ? '_' + r.pbn : '') : null;
    return r;
  });
  /* The key of a play (#plays/2026-12/20261217_12008_DPL_p3): date, song id, chart and _p<m>, m counting the plays of that chart on that
     day from the first (the 自己ベスト更新 ones too; as the names of the exported images of the plays) */
  (function () {
    var count = {};
    for (var k = rows.length - 1; k >= 0; k--) {
      var r = rows[k], base = r.dk + '_' + (r.song || '') + '_' + r.df;
      r.m = count[base] = (count[base] || 0) + 1;
      r.key = base + '_p' + r.m;
    }
  })();

  /* The short id of a play for a link to several (#plays/sel/<id>,...): as 自己ベスト更新's (the day from 2020-01-01, the song id and the
     chart in one number in base 36), with .2, .3 ... for the later plays of the same chart on the same day */
  var DIFFS = ['SPB', 'SPN', 'SPH', 'SPA', 'SPL', 'DPB', 'DPN', 'DPH', 'DPA', 'DPL', 'DBB', 'DBN', 'DBH', 'DBA', 'DBL'];
  var EPOCH = Date.UTC(2020, 0, 1);
  function shortId(r) {
    var days = Math.round((Date.UTC(Number(r.day.slice(0, 4)), Number(r.day.slice(5, 7)) - 1, Number(r.day.slice(8, 10))) - EPOCH) / 864e5);
    var d = DIFFS.indexOf(r.df), song = Number(r.song);
    if (days < 0 || d < 0 || !(song > 0)) { return r.key; }
    return ((days * 100000 + song) * 20 + d).toString(36) + (r.m > 1 ? '.' + r.m : '');
  }
  var byKey = {}, byShort = {};
  rows.forEach(function (r) { byKey[r.key] = r; byShort[shortId(r)] = r; });
  function rowOf(token) { return /^\d{8}_/.test(token) ? byKey[token] : byShort[token.toLowerCase()]; }

  var phone = window.matchMedia('(max-width: 760px)');
  var NO_IMAGE = 'このプレーのリザルト画像はありません';
  function num(k, h) {
    return { h: h, cls: 'r', key: function (r) { return r[k] == null ? -1 : r[k]; }, html: function (r) { return esc(N(r[k])); } };
  }
  var SONG = RSM.songCols(function (r) { return r.chart >= 0 ? RSM.charts[r.chart] : null; });
  var COLS = [
    { id: '#', h: '', key: function (r) { return r.ord; },
      html: function (r) { return '<span class="chk"></span><button type="button" class="link" data-i="' + r.i + '" title="この行へのリンクをコピー">🔗</button>'; } },
    { h: '画像', cls: 'c', key: function (r) { return r.img ? 1 : 0; },
      html: function (r) { return r.img ? '<button type="button" class="shot" data-i="' + r.i + '">表示</button>' : ''; } },
    { h: '曲名', cls: 'title', key: function (r) { return r.ti; }, html: function (r) { return '<span title="' + esc(r.ti) + '">' + esc(r.ti) + '</span>'; },
      td: function (r) { return r.df.charAt(2) === 'L' ? 'ct-L' : ''; } },
    SONG.artist, SONG.bpm, SONG.series,
    { h: '譜面', key: function (r) { return r.dfs; }, td: function (r) { return RSM.chartClass(r.df.charAt(2)); },
      html: function (r) { return r.db ? '<span title="' + esc(r.dfs) + '">' + esc(phone.matches ? r.df : RSM.dbChartShort(r.df, r.db)) + '</span>' : esc(r.dfs); } },
    { h: 'Lv', cls: 'r', key: function (r) { return r.lv == null ? -1 : r.lv; }, td: function (r) { return RSM.chartClass(r.df.charAt(2)); }, html: function (r) { return esc(N(r.lv)); } },
    { id: 'クリアランプ', h: 'クリア<span class="wide-only">ランプ</span>', key: function (r) { return LAMPS.indexOf(r.lamp); },
      html: function (r) { return phone.matches ? '<span title="' + esc(lampName(r.lamp)) + '">' + esc(SHORT[r.lamp] || lampName(r.lamp)) + '</span>' : esc(RSM.markText(lampName(r.lamp))); },
      td: function (r) { return r.lamp && r.lamp !== 'NP' ? 'lc-' + r.lamp : ''; } },
    { id: 'DJ LEVEL', h: 'DJ LV', key: function (r) { return GRADES.indexOf(r.dl); }, html: function (r) { return esc(N(r.dl)); } },
    { h: 'EXスコア', cls: 'r', key: function (r) { return r.ex == null ? -1 : r.ex; }, html: function (r) { return esc(N(r.ex)); } },
    { h: 'ミス', cls: 'r', key: function (r) { return r.ms == null ? 1e9 : r.ms; }, html: function (r) { return r.ms == null ? '-' : r.ms; } },
    { id: '自己ベスト', h: '<span class="wide-only">自己ベスト</span><span class="narrow-only">更新</span>', cls: 'c', key: function (r) { return r.pbKey ? 1 : 0; },
      html: function (r) { return r.pbKey ? '<button type="button" class="linkbtn pbl" data-i="' + r.i + '" title="自己ベスト更新タブのこの行を開きます">更新</button>' : ''; } },
    { h: 'コメント', cls: 'comment', key: function (r) { return r.cml; }, html: function (r) { return r.cm ? '<span title="' + esc(r.cm) + '">' + esc(r.cml) + '</span>' : ''; } },
    num('pg', 'PG'), num('gr', 'GR'), num('gd', 'GD'), num('bd', 'BD'), num('pr', 'PR'), num('cb', 'CB'), num('fast', 'FAST'), num('slow', 'SLOW'),
    { h: 'ゲージ', cls: 'r', key: function (r) { return r.gauge == null ? -1 : r.gauge; }, html: function (r) { return r.gauge == null ? '' : r.gauge + '%'; } },
    { h: '途中終了', key: function (r) { return r.end; }, html: function (r) { return esc(r.end); } },
    { h: '終了位置', key: function (r) { return r.endAt; }, html: function (r) { return esc(r.endAt); } },
    { h: 'オプション', key: function (r) { return r.op; }, html: function (r) { return esc(r.op); } },
    SONG.rate
  ];
  /* 表示設定: 🔗 and 画像 stay first (a phone hides 画像: a tap on the row shows the result); the rest as the client's (ids, required,
     off at first). A phone shows at first the song, the chart, Lv, the lamp, DJ LEVEL, EX, the miss count and 自己ベスト */
  var FIXED = COLS.slice(0, 2), LIST = COLS.slice(2);
  var SET = RSM.colSet('plays', 'プレー履歴', {
    table: $('pl-list'),
    ids: function () { return LIST.map(RSM.colId); },
    required: ['曲名', '譜面', 'Lv', 'クリアランプ', 'DJ LEVEL', 'EXスコア'],
    off: ['アーティスト', 'BPM', '登場作品', 'クリアレート'],
    phone: ['曲名', '譜面', 'Lv', 'クリアランプ', 'DJ LEVEL', 'EXスコア', 'ミス', '自己ベスト'],
    options: [RSM.markOption],
    onChange: function () { if (!$('tab-plays').hidden) { render(); } }
  });
  /* The columns drawn now; the sorted one by its id (null: in the order played) */
  var cols = COLS;
  function sortCol() { var i = state.sortId == null ? -1 : RSM.colIndex(cols, state.sortId); return i < 0 ? null : cols[i]; }

  /* chart: the chart (RSM.charts) whose plays are shown instead of the filtered ones (all periods).
     target: the key of the row picked (clicked, or given in the address), or of a day (20261217): its rows.
     sel: the keys of the rows chosen (kept across the periods) → the order they were chosen in (1, 2, ...: the link lists them so);
     view: the rows of a link to several (#plays/sel/...), in the order of the link until a column is sorted (linkOrder) */
  var state = { period: null, sortId: null, desc: true, open: {}, chart: null, all: false, target: '', sel: {}, anchor: null, picking: false, view: null, viewIds: '',
    linkOrder: true };
  var selSeq = 0;
  var shown = [];

  function filtered() {
    if (state.view) { return state.view.slice(); }
    var c = state.chart;
    if (c) {
      return rows.filter(function (r) { return c.sp != null ? r.db === c.side && r.chart === c.sp : !r.db && r.chart === c.i; });
    }
    var side = $('pl-side').value, text = $('pl-search').value.trim().toLowerCase();
    var img = $('pl-img').checked, noEnd = $('pl-noend').checked, pb = $('pl-pb').checked;
    return rows.filter(function (r) {
      return (!side || (side === 'DB' ? r.db : !r.db && r.df.indexOf(side) === 0))
        && (!img || r.img) && (!noEnd || !r.end) && (!pb || r.pbKey)
        && (!text || r.ti.toLowerCase().indexOf(text) >= 0 || r.cm.toLowerCase().indexOf(text) >= 0);
    });
  }
  function inPeriod(r) {
    if (state.chart || state.view) { return true; }
    var p = state.period;
    return !p || (p.length === 4 ? r.y === p : r.ym === p);
  }

  /* Year / month tree with the counts (and the same as a pull-down on a phone) */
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
    var o = '<option value="">すべて（' + list.length + '）</option>';
    order.forEach(function (y) {
      var open = !!state.open[y];
      var months = Object.keys(years[y].months).sort().reverse();
      h += '<li><div class="node"><button type="button" class="tw" data-y="' + y + '">' + (open ? '▼' : '▶') + '</button>' + pick(y, y + '年', years[y].n) + '</div>';
      if (open) {
        h += '<ul>' + months.map(function (ym) {
          return '<li><div class="node"><span class="tw leaf"></span>' + pick(ym, Number(ym.slice(5)) + '月', years[y].months[ym]) + '</div></li>';
        }).join('') + '</ul>';
      }
      h += '</li>';
      o += '<option value="' + y + '">' + y + '年（' + years[y].n + '）</option>' + months.map(function (ym) {
        return '<option value="' + ym + '">　' + y + '年' + Number(ym.slice(5)) + '月（' + years[y].months[ym] + '）</option>';
      }).join('');
    });
    $('pl-tree').innerHTML = h + '</ul></li></ul>';
    $('pl-period').innerHTML = o;
    $('pl-period').value = state.period;
    var n = ($('pl-search').value.trim() ? 1 : 0) + ['pl-img', 'pl-noend', 'pl-pb'].filter(function (id) { return $(id).checked; }).length;
    var open2 = $('pl-more').getAttribute('aria-expanded') === 'true';
    $('pl-more').textContent = '絞り込み' + (n ? '（' + n + '）' : '') + (open2 ? ' ▲' : ' ▼');
    $('pl-more').classList.toggle('changed', n > 0);
  }

  function renderHead() {
    cols = FIXED.concat(SET.shown(LIST));
    var sorted = sortCol();
    $('pl-list').tHead.innerHTML = '<tr>' + cols.map(function (c, i) {
      var arrow = !(state.view && state.linkOrder) && c === sorted ? ' <span class="arrow">' + (state.desc ? '▼' : '▲') + '</span>' : '';
      return '<th data-c="' + i + '"' + (c.cls === 'r' || c.cls === 'c' ? ' class="' + c.cls + '"' : '') + (i >= FIXED.length ? ' draggable="true"' : '')
        + '>' + c.h + arrow + '</th>';
    }).join('') + '</tr>';
    $('pl-list').colsShown = cols;
  }

  function rowClass(r) {
    var c = [r.key === state.target ? 'target' : r.dk === state.target ? 'target-day' : '', !state.view && state.sel[r.key] ? 'chosen' : ''].join(' ').trim();
    return c ? ' class="' + c + '"' : '';
  }

  /* The plays of the period by day (newest first); within a day in the order played, or by the column clicked. A link to several shows
     its rows in the order of the link (the order chosen), a day's heading over each run of plays of one day, until a column is sorted */
  function renderList(list) {
    var rowsIn = list.filter(inPeriod);
    var col = sortCol(), dir = state.desc ? -1 : 1;
    var byLink = state.view && state.linkOrder;
    var days = {}, groups = [];
    rowsIn.forEach(function (r) {
      if (byLink) {
        var last = groups[groups.length - 1];
        if (last && last.d === r.day) { last.g.push(r); } else { groups.push({ d: r.day, g: [r] }); }
        days[r.day] = 1;
      } else {
        if (!days[r.day]) { days[r.day] = { d: r.day, g: [] }; groups.push(days[r.day]); }
        days[r.day].g.push(r);
      }
    });
    if (!byLink) { groups.sort(function (a, b) { return a.d < b.d ? 1 : a.d > b.d ? -1 : 0; }); }
    shown = [];
    var h = '', count = 0, cut = false, links = !state.view && !state.chart;
    for (var k = 0; k < groups.length; k++) {
      var d = groups[k].d, g = groups[k].g;
      if (!state.all && count >= LIMIT) { cut = true; break; }
      if (!byLink) {
        g.sort(function (a, b) {
          var c = 0;
          if (col) {
            var x = col.key(a), y = col.key(b);
            c = (x < y ? -1 : x > y ? 1 : 0) * dir;
          }
          return c !== 0 ? c : b.ord - a.ord;
        });
      }
      var charts = {}, pbs = 0;
      g.forEach(function (r) { charts[r.ti + '\t' + r.df] = 1; if (r.pbKey) { pbs++; } });
      var date = new Date(Number(d.slice(0, 4)), Number(d.slice(5, 7)) - 1, Number(d.slice(8, 10)));
      var dk = d.replace(/-/g, '');
      h += '<tr class="day' + (dk === state.target ? ' target-day' : '') + '" data-d="' + dk + '"><td colspan="' + cols.length + '">'
        + (links ? '<button type="button" class="link" title="この日のプレーへのリンクをコピー">🔗</button> ' : '')
        + d.replace(/-/g, '/') + '（' + WD[date.getDay()] + '）　' + g.length + ' プレー（'
        + Object.keys(charts).length + ' 譜面）' + (pbs ? '　自己ベスト更新 ' + pbs : '') + '</td></tr>';
      g.forEach(function (r) {
        shown.push(r);
        h += '<tr data-i="' + r.i + '"' + rowClass(r) + '>' + cols.map(function (c) {
          var cls = [c.cls || '', c.td ? c.td(r) : ''].join(' ').trim();
          return '<td' + (cls ? ' class="' + cls + '"' : '') + '>' + c.html(r) + '</td>';
        }).join('') + '</tr>';
      });
      count += g.length;
    }
    if (cut) {
      h += '<tr class="day"><td colspan="' + cols.length + '">ここまで ' + count + ' プレー（全 ' + rowsIn.length + ' プレー）　'
        + '<button type="button" class="more" id="pl-showall">残りも表示</button></td></tr>';
    }
    $('pl-list').tBodies[0].innerHTML = h;
    markOrder();
    $('pl-empty').hidden = rowsIn.length > 0;
    var all = {}, pbAll = 0, ends = 0;
    rowsIn.forEach(function (r) { all[r.ti + '\t' + r.df] = 1; if (r.pbKey) { pbAll++; } if (r.end) { ends++; } });
    $('pl-summary').textContent = rowsIn.length + ' プレー（' + Object.keys(all).length + ' 譜面・' + Object.keys(days).length + ' 日）'
      + '　自己ベスト更新 ' + pbAll + '・途中終了 ' + ends
      + (state.chart && rowsIn.length ? '　最高 EX ' + Math.max.apply(null, rowsIn.map(function (r) { return r.ex || 0; })) : '')
      + '　（時刻は出さず、1日の中は新しいプレーから）';
  }

  /* The address: one chart's plays, the plays chosen, or the period and the row or day picked */
  function hashParts() {
    return state.chart ? ['plays', 'chart', String(state.chart.i)] : state.view ? ['plays', 'sel', state.viewIds] : ['plays', state.period, state.target];
  }

  function render() {
    var list = filtered();
    if (!state.chart && !state.view) { renderTree(list); }
    renderHead();
    renderList(list);
    RSM.setHash(hashParts());
  }
  function onPhoneChange() { if (!$('tab-plays').hidden) { render(); } }
  if (phone.addEventListener) { phone.addEventListener('change', onPhoneChange); } else if (phone.addListener) { phone.addListener(onPhoneChange); }

  /* Picks a row or a day (key: the row's key, or the day's 20261217; '' for none): highlighted, and in the address */
  function pick(key) {
    state.target = key;
    Array.prototype.forEach.call($('pl-list').tBodies[0].rows, function (tr) {
      var r = tr.dataset.i ? rows[Number(tr.dataset.i)] : null;
      tr.classList.toggle('target', !!r && !!key && r.key === key);
      tr.classList.toggle('target-day', !!key && (r ? r.dk : tr.dataset.d) === key);
    });
    RSM.setHash(hashParts());
  }

  /* Choosing several rows for one link: Ctrl+click (Shift+click: the rows between), or a tap in 選択 mode */
  /* In the order chosen (the link lists them so) */
  function selKeys() {
    return rows.filter(function (r) { return state.sel[r.key]; })
      .sort(function (a, b) { return state.sel[a.key] - state.sel[b.key]; }).map(function (r) { return r.key; });
  }
  /* Several at once (Shift+click, a day's heading): in the order shown */
  function choose(list, on) {
    list.forEach(function (r) {
      if (!on) { delete state.sel[r.key]; } else if (!state.sel[r.key]) { state.sel[r.key] = ++selSeq; }
    });
    Array.prototype.forEach.call($('pl-list').tBodies[0].rows, function (tr) {
      if (tr.dataset.i) { tr.classList.toggle('chosen', !!state.sel[rows[Number(tr.dataset.i)].key]); }
    });
    markOrder();
    updateSelBar();
  }
  /* While choosing: the place of each chosen row in the link (1, 2, ...) over its 🔗 cell; none in the view of several */
  function markOrder() {
    var rank = {};
    if (!state.view) { selKeys().forEach(function (k, n) { rank[k] = n + 1; }); }
    Array.prototype.forEach.call($('pl-list').tBodies[0].rows, function (tr) {
      if (!tr.dataset.i) { return; }
      var td = tr.cells[0], n = rank[rows[Number(tr.dataset.i)].key];
      if (n) { td.setAttribute('data-n', n); } else { td.removeAttribute('data-n'); }
    });
  }
  function toggleRow(r, range) {
    var a = range && state.anchor ? shown.indexOf(state.anchor) : -1, b = shown.indexOf(r);
    if (a >= 0 && b >= 0) { choose(shown.slice(Math.min(a, b), Math.max(a, b) + 1), true); } else { choose([r], !state.sel[r.key]); }
    state.anchor = r;
  }
  function updateSelBar() {
    var n = selKeys().length;
    $('pl-selbar').hidden = n === 0;
    $('pl-selcount').textContent = n + ' 件選択中';
    $('tab-plays').classList.toggle('selecting', n > 0);
  }
  function base() { return location.href.split('#')[0]; }
  function idsOf(keys) { return keys.map(function (k) { return shortId(byKey[k]); }).join(','); }
  function linkOf(ym, key) { return base() + '#plays/' + ym + '/' + key; }

  $('pl-tree').addEventListener('click', function (e) {
    var t = e.target.closest('button');
    if (!t) { return; }
    if (t.dataset.y) {
      state.open[t.dataset.y] = !state.open[t.dataset.y];
      renderTree(filtered());
    } else if (t.dataset.p !== undefined) {
      state.period = t.dataset.p;
      state.all = false;
      state.target = '';
      render();
    }
  });
  $('pl-period').addEventListener('change', function () {
    state.period = this.value;
    if (state.period) { state.open[state.period.slice(0, 4)] = true; }
    state.all = false;
    state.target = '';
    render();
  });
  $('pl-more').addEventListener('click', function () {
    var open = this.getAttribute('aria-expanded') !== 'true';
    this.setAttribute('aria-expanded', open ? 'true' : 'false');
    this.closest('.filters').classList.toggle('open', open);
    renderTree(filtered());
  });
  $('pl-list').tHead.addEventListener('click', function (e) {
    var th = e.target.closest('th');
    if (!th) { return; }
    var c = Number(th.dataset.c);
    /* Numbers from the largest first; the days stay newest first. The link's own order first: the first click sorts as usual */
    var byLink = state.view && state.linkOrder;
    if (state.view) { state.linkOrder = false; }
    state.desc = !byLink && sortCol() === cols[c] ? !state.desc : cols[c].cls === 'r' || c === 0;
    state.sortId = RSM.colId(cols[c]);
    renderHead();
    renderList(filtered());
  });
  ['pl-side', 'pl-img', 'pl-noend', 'pl-pb'].forEach(function (id) { $(id).addEventListener('change', function () { state.all = false; render(); }); });
  $('pl-search').addEventListener('input', function () { state.all = false; render(); });
  $('pl-viewexit').addEventListener('click', function () { location.hash = '#plays'; });
  $('pl-pickmode').addEventListener('click', function () {
    state.picking = !state.picking;
    this.classList.toggle('on', state.picking);
    $('tab-plays').classList.toggle('picking', state.picking);
  });
  $('pl-selcopy').addEventListener('click', function () {
    var keys = selKeys();
    RSM.copyText(base() + '#plays/sel/' + idsOf(keys), function (ok) { RSM.toast(ok ? keys.length + ' 件へのリンクをコピーしました' : 'コピーできませんでした'); });
  });
  $('pl-selshow').addEventListener('click', function () { location.hash = '#plays/sel/' + idsOf(selKeys()); });
  $('pl-selclear').addEventListener('click', function () { state.anchor = null; choose(rows, false); });
  $('pl-viewcopy').addEventListener('click', function () {
    RSM.copyText(base() + '#plays/sel/' + state.viewIds, function (ok) {
      RSM.toast(ok ? state.view.length + ' 件へのリンクをコピーしました' : 'コピーできませんでした。アドレス欄の URL がこの表示へのリンクです');
    });
  });

  /* Result screen images of the shown rows (in the order shown), in the page's image viewer. In the view of several the viewer is docked
     beside the list (above it on a phone), as 自己ベスト更新's (the same choice of 上下 / 左右 and size, remembered by the browser) */
  var lb = { list: [], pos: 0 };
  var lbHome = $('lightbox').parentNode, lbAfter = $('lightbox').nextSibling;
  var viewer = {
    move: function (d) {
      var p = lb.pos + d;
      if (p >= 0 && p < lb.list.length) { lb.pos = p; showImage(); }
    },
    close: function () { $('lightbox').hidden = true; $('lbImg').removeAttribute('src'); showSplit(); }
  };
  function docked() { return $('lightbox').classList.contains('docked') && $('lightbox').parentNode === $('tab-plays').querySelector('.body'); }
  function showSplit() { $('pl-split').classList.toggle('on', docked() && !$('lightbox').hidden); }
  function dock(on) {
    var el = $('lightbox');
    if (on) {
      var body = $('tab-plays').querySelector('.body');
      body.appendChild($('pl-split'));
      body.appendChild(el);
      el.classList.add('docked');
      applySize();
    } else if (docked()) {
      el.classList.remove('docked');
      lbHome.insertBefore(el, lbAfter);
      el.style.flexBasis = '';
    }
    showSplit();
  }
  var LAYOUT_KEY = 'rsm.pb.layout';
  function stacked() { return $('tab-plays').classList.contains('stack'); }
  function sizeKey() { return 'rsm.pb.size.' + (stacked() ? 'stack' : 'side'); }
  function wide() { return window.matchMedia('(min-width: 761px)').matches; }
  function applySize() {
    var share = null;
    try { share = Number(RSM.load(sizeKey())) || null; } catch (e) { /* no storage */ }
    $('lightbox').style.flexBasis = docked() && wide() && share ? (share * 100).toFixed(1) + '%' : '';
  }
  function setStack(on) {
    $('tab-plays').classList.toggle('stack', on);
    $('pl-layout').textContent = on ? '左右に並べる' : '上下に並べる';
    if (docked()) { applySize(); }
  }
  $('pl-layout').addEventListener('click', function () {
    setStack(!stacked());
    try { RSM.save(LAYOUT_KEY, stacked() ? 'stack' : 'side'); } catch (e) { /* only for this visit */ }
  });
  window.addEventListener('resize', function () { if (docked()) { applySize(); } });
  (function () {
    var split = $('pl-split'), dragging = false;
    split.addEventListener('pointerdown', function (e) { dragging = true; split.setPointerCapture(e.pointerId); split.classList.add('drag'); e.preventDefault(); });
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
    split.addEventListener('dblclick', function () { try { RSM.remove(sizeKey()); } catch (e) { /* no storage */ } applySize(); });
  })();

  function openImage(i) {
    lb.list = shown.filter(function (r) { return r.img; });
    lb.pos = Math.max(0, lb.list.findIndex(function (r) { return r.i === i; }));
    RSM.viewer = viewer;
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
    var parts = [];
    if (r.lamp) { parts.push('<span class="lb-lamp" style="background: var(--lamp-' + esc(r.lamp) + ', #ddd)">' + esc(lampName(r.lamp)) + '</span>'); }
    if (r.dl) { parts.push(esc(r.dl)); }
    if (r.ex != null) { parts.push('EX ' + r.ex); }
    if (r.ms != null) { parts.push('ミス ' + r.ms); }
    if (r.end) { parts.push(esc(r.end) + (r.endAt ? ' ' + esc(r.endAt) : '')); }
    if (r.pbKey) { parts.push('自己ベスト更新'); }
    $('lbSummary').innerHTML = parts.map(function (p) { return '<span class="lb-part">' + p + '</span>'; }).join(' , ');
    $('lbComment').textContent = r.cm;
    $('lbComment').hidden = !r.cm;
    $('lbCaption').textContent = r.t.replace(/-/g, '/') + (r.op ? '　' + r.op : '') + '　(' + (lb.pos + 1) + '/' + lb.list.length + ')';
    $('lbPrev').disabled = lb.pos === 0;
    $('lbNext').disabled = lb.pos >= lb.list.length - 1;
    /* The row behind follows the image shown (highlighted, and the address is the link to it) */
    if (state.chart) {
      Array.prototype.forEach.call($('pl-list').querySelectorAll('tr.target'), function (x) { x.classList.remove('target'); });
      var t = $('pl-list').querySelector('tr[data-i="' + r.i + '"]');
      if (t) { t.classList.add('target'); }
    } else { pick(r.key); }
    if (docked()) {
      var tr = $('pl-list').querySelector('tr.target');
      if (tr) { tr.scrollIntoView({ block: 'nearest' }); }
    }
  }

  /* Shift+click chooses rows: no text selection then */
  $('pl-list').tBodies[0].addEventListener('mousedown', function (e) { if (e.shiftKey) { e.preventDefault(); } });
  $('pl-list').tBodies[0].addEventListener('click', function (e) {
    if (e.target.id === 'pl-showall') { state.all = true; renderList(filtered()); return; }
    var b = e.target.closest('.shot');
    if (b) { openImage(Number(b.dataset.i)); return; }
    var free = !state.view && !state.chart;
    var day = e.target.closest('tr[data-d]');
    if (day) {
      if (!free) { return; }
      var dk = day.dataset.d;
      if ((e.ctrlKey || e.metaKey || state.picking) && !e.target.closest('.link')) {
        /* The day's heading: all its rows chosen, or none when they all were */
        var ofDay = shown.filter(function (x) { return x.dk === dk; });
        choose(ofDay, !ofDay.every(function (x) { return state.sel[x.key]; }));
      } else if (e.target.closest('.link')) {
        pick(dk);
        RSM.copyText(linkOf(dk.slice(0, 4) + '-' + dk.slice(4, 6), dk), function (ok) {
          RSM.toast(ok ? 'リンクをコピーしました: ' + dk.slice(0, 4) + '/' + dk.slice(4, 6) + '/' + dk.slice(6) + ' のプレー' : 'コピーできませんでした。アドレス欄の URL がこの日へのリンクです');
        });
      } else if (!window.getSelection().toString()) {
        pick(state.target === dk ? '' : dk);
      }
      return;
    }
    var tr = e.target.closest('tr[data-i]');
    if (!tr) { return; }
    var r = rows[Number(tr.dataset.i)];
    if (e.target.closest('.pbl')) { location.hash = '#pb/' + r.ym + '/' + r.pbKey; return; }
    if (free && (e.ctrlKey || e.metaKey || e.shiftKey || state.picking) && !e.target.closest('.link')) { toggleRow(r, e.shiftKey); return; }
    if (e.target.closest('.link')) {
      if (free) { pick(r.key); }
      RSM.copyText(linkOf(r.ym, r.key), function (ok) {
        RSM.toast(ok ? 'リンクをコピーしました: ' + r.ti + ' [' + r.dfs + ']' : 'コピーできませんでした。アドレス欄の URL がこの行へのリンクです');
      });
      return;
    }
    if (window.getSelection().toString()) { return; }
    if (state.view || phone.matches) {
      /* The view of several, or a phone (no 表示 column): a row shows its result screen, or says there is none */
      if (r.img) { openImage(r.i); } else { if (!state.chart) { pick(r.key); } RSM.toast(NO_IMAGE); }
    } else if (!state.chart) {
      /* A click picks the row, or unpicks it */
      pick(state.target === r.key ? '' : r.key);
    }
  });

  /* Makes a row visible whatever the filters were: its month, every side, no search and no check */
  function reveal(r) {
    state.period = r.ym;
    state.open[r.y] = true;
    $('pl-side').value = '';
    $('pl-search').value = '';
    ['pl-img', 'pl-noend', 'pl-pb'].forEach(function (id) { $(id).checked = false; });
    state.all = true;
  }

  /* The view of several (#plays/sel/<id>,...): only those rows, every filter off, the first result screen beside the list */
  function enterView(ids) {
    var seen = {}, list = [], missing = 0;
    ids.split(',').filter(Boolean).forEach(function (t) {
      var r = rowOf(t.trim());
      if (!r) { missing++; } else if (!seen[r.key]) { seen[r.key] = true; list.push(r); }
    });
    state.view = list;
    state.viewIds = list.map(shortId).join(',');
    state.linkOrder = true;
    state.chart = null;
    state.target = '';
    $('tab-plays').classList.add('viewing', 'selview');
    $('pl-viewbar').hidden = false;
    $('pl-viewcopy').hidden = false;
    $('pl-layout').hidden = false;
    $('pl-viewtext').innerHTML = '<span class="wide-only">選んだ ' + list.length + ' プレーを表示中' + (missing ? '（見つからない ' + missing + ' 件）' : '') + '</span>' +
      '<span class="narrow-only">選択 ' + list.length + ' 件' + (missing ? '（不明 ' + missing + '）' : '') + '</span>';
    dock(true);
    render();
    updateSelBar();
    var first = shown.filter(function (x) { return x.img; })[0];
    if (first) { openImage(first.i); } else { viewer.close(); }
  }
  function leaveView() {
    state.view = null;
    state.viewIds = '';
    $('tab-plays').classList.remove('selview');
    if (RSM.viewer === viewer) { viewer.close(); }
    dock(false);
  }

  var savedLayout = null;
  try { savedLayout = RSM.load(LAYOUT_KEY); } catch (e) { /* no storage */ }
  setStack(savedLayout !== 'side');

  /* #plays, #plays/2026-12 (a month) or #plays/2026 (a year), #plays/2026-12/20261217_12008_DPL_p3 (a play; also without the month),
     #plays/2026-12/20261217 (a day), #plays/sel/<id>,... (the plays chosen), #plays/chart/<chart index> (one chart's plays) */
  RSM.tabs.plays = {
    hide: function () {
      if (state.view) { leaveView(); } else if (RSM.viewer === viewer && !$('lightbox').hidden) { viewer.close(); }
    },
    show: function (args) {
      if (state.view && args[0] !== 'sel') { leaveView(); }
      if (args[0] === 'sel') {
        $('pl-viewbar').hidden = false;
        enterView(args[1] || '');
        return;
      }
      var c = args[0] === 'chart' ? RSM.charts[Number(args[1])] : null;
      state.chart = c || null;
      $('tab-plays').classList.toggle('viewing', !!c);
      $('pl-viewbar').hidden = !c;
      $('pl-viewcopy').hidden = true;
      $('pl-layout').hidden = true;
      updateSelBar();
      state.all = false;
      if (c) {
        $('pl-viewtext').textContent = c.title + ' [' + (c.sp != null ? c.diff + '（' + RSM.sideName(c.side) + '）' : c.diff) + '] のプレー';
        render();
        return;
      }
      /* A play or a day without its month: the month from the date */
      if (/^\d{8}(_|$)/.test(args[0] || '')) { args = [args[0].slice(0, 4) + '-' + args[0].slice(4, 6), args[0]]; }
      if (/^\d{4}(-\d{2})?$/.test(args[0] || '')) {
        state.period = args[0];
        state.open[args[0].slice(0, 4)] = true;
        state.target = '';
      } else if (state.period == null) {
        /* At first: the newest month */
        state.period = rows.length ? rows[0].ym : '';
        if (state.period) { state.open[state.period.slice(0, 4)] = true; }
      }
      var key = args[1] || '';
      var r = /^\d{8}_/.test(key) ? byKey[key] : null;
      var dayRows = /^\d{8}$/.test(key) ? rows.filter(function (x) { return x.dk === key; }) : [];
      if (r) { reveal(r); state.target = r.key; } else if (dayRows.length) { reveal(dayRows[0]); state.target = key; }
      render();
      var tr = r ? $('pl-list').querySelector('tr.target') : dayRows.length ? $('pl-list').querySelector('tr.day.target-day') : null;
      if (tr) {
        tr.scrollIntoView({ block: r ? 'center' : 'start' });
        if (!r) {
          var sc = tr.parentNode;
          while (sc && sc !== document.body && sc.scrollHeight <= sc.clientHeight) { sc = sc.parentNode; }
          if (sc) { sc.scrollTop -= $('pl-list').tHead.offsetHeight; }
        }
      }
      /* A link to one play opens its result screen at once (the row stays highlighted behind it) */
      if (r && r.img && shown.indexOf(r) >= 0) { openImage(r.i); }
    }
  };
  /* The score list's double click on a chart */
  RSM.openPlays = function (chartIndex) { location.hash = '#plays/chart/' + chartIndex; };
})();
