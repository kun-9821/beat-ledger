/* プレー履歴 tab (when the export has it: data/plays.js, window.RSM_PLAYS; null when not exported, then the tab isn't shown).
   Every play of the player, newest first, by day (the site has no play times: within a day the newest first, by the order of the plays).
   A chart's plays only with #plays/chart/<chart index> (the score list's double click) */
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
  /* Rows shown at once at most (a long period has thousands of plays); the rest after 「さらに表示」 */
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
    r.img = at(a, 18) ? 'images/' + a[18] + '.jpg' : null;
    r.db = at(a, 20) ? dbCodes[a[20] - 1] || null : null;
    if (r.db) { r.df = 'DB' + r.df.charAt(2); }
    r.dfs = r.db ? r.df + '（' + RSM.sideName(r.db) + '）' : r.df;
    r.cml = r.cm.replace(/\s*\n\s*/g, ' ');
    r.day = r.t.slice(0, 10);
    r.ym = r.t.slice(0, 7);
    r.y = r.t.slice(0, 4);
    /* The 自己ベスト更新 row of the play (its key as pb.js makes it) */
    r.pbKey = r.pbn ? r.t.replace(/\D/g, '') + '_' + (r.song || '') + '_' + r.df + (r.pbn > 1 ? '_' + r.pbn : '') : null;
    return r;
  });

  var phone = window.matchMedia('(max-width: 760px)');
  var NO_IMAGE = 'このプレーのリザルト画像はありません';
  function num(k, h) {
    return { h: h, cls: 'r', key: function (r) { return r[k] == null ? -1 : r[k]; }, html: function (r) { return esc(N(r[k])); } };
  }
  var COLS = [
    { h: '画像', cls: 'c', key: function (r) { return r.img ? 1 : 0; },
      html: function (r) { return r.img ? '<button type="button" class="shot" data-i="' + r.i + '">表示</button>' : ''; } },
    { h: '曲名', cls: 'title', key: function (r) { return r.ti; }, html: function (r) { return '<span title="' + esc(r.ti) + '">' + esc(r.ti) + '</span>'; } },
    { h: '譜面', key: function (r) { return r.dfs; },
      html: function (r) { return phone.matches && r.db ? '<span title="' + esc(r.dfs) + '">' + esc(r.df) + '</span>' : esc(r.dfs); } },
    { h: 'Lv', cls: 'r', key: function (r) { return r.lv == null ? -1 : r.lv; }, html: function (r) { return esc(N(r.lv)); } },
    { h: 'クリア<span class="wide-only">ランプ</span>', key: function (r) { return LAMPS.indexOf(r.lamp); },
      html: function (r) { return phone.matches ? '<span title="' + esc(lampName(r.lamp)) + '">' + esc(SHORT[r.lamp] || lampName(r.lamp)) + '</span>' : esc(lampName(r.lamp)); },
      td: function (r) { return r.lamp && r.lamp !== 'NP' ? 'lamp-' + r.lamp : ''; } },
    { h: 'DJ LEVEL', key: function (r) { return GRADES.indexOf(r.dl); }, html: function (r) { return esc(N(r.dl)); } },
    { h: 'EXスコア', cls: 'r', key: function (r) { return r.ex == null ? -1 : r.ex; }, html: function (r) { return esc(N(r.ex)); } },
    { h: 'ミス', cls: 'r', key: function (r) { return r.ms == null ? 1e9 : r.ms; }, html: function (r) { return r.ms == null ? '-' : r.ms; } },
    { h: '<span class="wide-only">自己ベスト</span><span class="narrow-only">更新</span>', cls: 'c', key: function (r) { return r.pbKey ? 1 : 0; },
      html: function (r) { return r.pbKey ? '<button type="button" class="linkbtn pbl" data-i="' + r.i + '" title="自己ベスト更新タブのこの行を開きます">更新</button>' : ''; } },
    { h: 'コメント', cls: 'comment', key: function (r) { return r.cml; }, html: function (r) { return r.cm ? '<span title="' + esc(r.cm) + '">' + esc(r.cml) + '</span>' : ''; } },
    num('pg', 'PG'), num('gr', 'GR'), num('gd', 'GD'), num('bd', 'BD'), num('pr', 'PR'), num('cb', 'CB'), num('fast', 'FAST'), num('slow', 'SLOW'),
    { h: 'ゲージ', cls: 'r', key: function (r) { return r.gauge == null ? -1 : r.gauge; }, html: function (r) { return r.gauge == null ? '' : r.gauge + '%'; } },
    { h: '途中終了', key: function (r) { return r.end; }, html: function (r) { return esc(r.end); } },
    { h: '終了位置', key: function (r) { return r.endAt; }, html: function (r) { return esc(r.endAt); } },
    { h: 'オプション', key: function (r) { return r.op; }, html: function (r) { return esc(r.op); } }
  ];

  /* chart: the chart (RSM.charts) whose plays are shown instead of the filtered ones (all periods) */
  var state = { period: null, sort: -1, desc: true, open: {}, chart: null, all: false };
  var shown = [];

  function filtered() {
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
    if (state.chart) { return true; }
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
    $('pl-list').tHead.innerHTML = '<tr>' + COLS.map(function (c, i) {
      var arrow = state.sort === i ? ' <span class="arrow">' + (state.desc ? '▼' : '▲') + '</span>' : '';
      return '<th data-c="' + i + '"' + (c.cls === 'r' || c.cls === 'c' ? ' class="' + c.cls + '"' : '') + '>' + c.h + arrow + '</th>';
    }).join('') + '</tr>';
  }

  /* The plays of the period by day (newest first); within a day in the order played, or by the column clicked */
  function renderList(list) {
    var rowsIn = list.filter(inPeriod);
    var col = state.sort >= 0 ? COLS[state.sort] : null, dir = state.desc ? -1 : 1;
    var days = {}, dayOrder = [];
    rowsIn.forEach(function (r) {
      if (!days[r.day]) { days[r.day] = []; dayOrder.push(r.day); }
      days[r.day].push(r);
    });
    dayOrder.sort().reverse();
    shown = [];
    var h = '', count = 0, cut = false;
    for (var k = 0; k < dayOrder.length; k++) {
      var d = dayOrder[k], g = days[d];
      if (!state.all && count >= LIMIT) { cut = true; break; }
      g.sort(function (a, b) {
        var c = 0;
        if (col) {
          var x = col.key(a), y = col.key(b);
          c = (x < y ? -1 : x > y ? 1 : 0) * dir;
        }
        return c !== 0 ? c : b.ord - a.ord;
      });
      var charts = {}, pbs = 0;
      g.forEach(function (r) { charts[r.ti + '\t' + r.df] = 1; if (r.pbKey) { pbs++; } });
      var date = new Date(Number(d.slice(0, 4)), Number(d.slice(5, 7)) - 1, Number(d.slice(8, 10)));
      h += '<tr class="day"><td colspan="' + COLS.length + '">' + d.replace(/-/g, '/') + '（' + WD[date.getDay()] + '）　' + g.length + ' プレー（'
        + Object.keys(charts).length + ' 譜面）' + (pbs ? '　自己ベスト更新 ' + pbs : '') + '</td></tr>';
      g.forEach(function (r) {
        shown.push(r);
        h += '<tr data-i="' + r.i + '">' + COLS.map(function (c) {
          var cls = [c.cls || '', c.td ? c.td(r) : ''].join(' ').trim();
          return '<td' + (cls ? ' class="' + cls + '"' : '') + '>' + c.html(r) + '</td>';
        }).join('') + '</tr>';
      });
      count += g.length;
    }
    if (cut) {
      h += '<tr class="day"><td colspan="' + COLS.length + '">ここまで ' + count + ' プレー（全 ' + rowsIn.length + ' プレー）　'
        + '<button type="button" class="more" id="pl-showall">残りも表示</button></td></tr>';
    }
    $('pl-list').tBodies[0].innerHTML = h;
    $('pl-empty').hidden = rowsIn.length > 0;
    var all = {}, pbAll = 0, ends = 0;
    rowsIn.forEach(function (r) { all[r.ti + '\t' + r.df] = 1; if (r.pbKey) { pbAll++; } if (r.end) { ends++; } });
    $('pl-summary').textContent = rowsIn.length + ' プレー（' + Object.keys(all).length + ' 譜面・' + dayOrder.length + ' 日）'
      + '　自己ベスト更新 ' + pbAll + '・途中終了 ' + ends
      + (state.chart && rowsIn.length ? '　最高 EX ' + Math.max.apply(null, rowsIn.map(function (r) { return r.ex || 0; })) : '')
      + '　（時刻は出さず、1日の中は新しいプレーから）';
  }

  function render() {
    var list = filtered();
    if (!state.chart) { renderTree(list); }
    renderHead();
    renderList(list);
    RSM.setHash(state.chart ? ['plays', 'chart', String(state.chart.i)] : ['plays', state.period]);
  }
  function onPhoneChange() { if (!$('tab-plays').hidden) { render(); } }
  if (phone.addEventListener) { phone.addEventListener('change', onPhoneChange); } else if (phone.addListener) { phone.addListener(onPhoneChange); }

  $('pl-tree').addEventListener('click', function (e) {
    var t = e.target.closest('button');
    if (!t) { return; }
    if (t.dataset.y) {
      state.open[t.dataset.y] = !state.open[t.dataset.y];
      renderTree(filtered());
    } else if (t.dataset.p !== undefined) {
      state.period = t.dataset.p;
      state.all = false;
      render();
    }
  });
  $('pl-period').addEventListener('change', function () {
    state.period = this.value;
    if (state.period) { state.open[state.period.slice(0, 4)] = true; }
    state.all = false;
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
    /* Numbers from the largest first; the days stay newest first */
    state.desc = state.sort === c ? !state.desc : COLS[c].cls === 'r' || c === 0;
    state.sort = c;
    renderHead();
    renderList(filtered());
  });
  ['pl-side', 'pl-img', 'pl-noend', 'pl-pb'].forEach(function (id) { $(id).addEventListener('change', function () { state.all = false; render(); }); });
  $('pl-search').addEventListener('input', function () { state.all = false; render(); });
  $('pl-viewexit').addEventListener('click', function () { location.hash = '#plays'; });

  /* Result screen images of the shown rows (in the order shown), in the page's image viewer */
  var lb = { list: [], pos: 0 };
  var viewer = {
    move: function (d) {
      var p = lb.pos + d;
      if (p >= 0 && p < lb.list.length) { lb.pos = p; showImage(); }
    },
    close: function () { $('lightbox').hidden = true; $('lbImg').removeAttribute('src'); }
  };
  function openImage(i) {
    lb.list = shown.filter(function (r) { return r.img; });
    lb.pos = Math.max(0, lb.list.findIndex(function (r) { return r.i === i; }));
    RSM.viewer = viewer;
    $('lightbox').hidden = false;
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
    var tr = $('pl-list').querySelector('tr[data-i="' + r.i + '"]');
    Array.prototype.forEach.call($('pl-list').querySelectorAll('tr.target'), function (x) { x.classList.remove('target'); });
    if (tr) { tr.classList.add('target'); }
  }

  $('pl-list').tBodies[0].addEventListener('click', function (e) {
    if (e.target.id === 'pl-showall') { state.all = true; renderList(filtered()); return; }
    var b = e.target.closest('.shot');
    if (b) { openImage(Number(b.dataset.i)); return; }
    var tr = e.target.closest('tr[data-i]');
    if (!tr) { return; }
    var r = rows[Number(tr.dataset.i)];
    if (e.target.closest('.pbl')) { location.hash = '#pb/' + r.ym + '/' + r.pbKey; return; }
    if (phone.matches) {
      /* A phone has no 表示 column: a tap on the row shows its result screen, or says there is none */
      if (r.img) { openImage(r.i); } else { RSM.toast(NO_IMAGE); }
    }
  });

  /* #plays, #plays/2026-12 (a month) or #plays/2026 (a year), #plays/chart/<chart index> (one chart's plays) */
  RSM.tabs.plays = {
    hide: function () { if (RSM.viewer === viewer && !$('lightbox').hidden) { viewer.close(); } },
    show: function (args) {
      var c = args[0] === 'chart' ? RSM.charts[Number(args[1])] : null;
      state.chart = c || null;
      $('tab-plays').classList.toggle('viewing', !!c);
      $('pl-viewbar').hidden = !c;
      if (c) {
        $('pl-viewtext').textContent = c.title + ' [' + (c.sp != null ? c.diff + '（' + RSM.sideName(c.side) + '）' : c.diff) + '] のプレー';
      } else if (/^\d{4}(-\d{2})?$/.test(args[0] || '')) {
        state.period = args[0];
        state.open[args[0].slice(0, 4)] = true;
      } else if (state.period == null) {
        /* At first: the newest month */
        state.period = rows.length ? rows[0].ym : '';
        if (state.period) { state.open[state.period.slice(0, 4)] = true; }
      }
      state.all = false;
      render();
    }
  };
  /* The score list's double click on a chart */
  RSM.openPlays = function (chartIndex) { location.hash = '#plays/chart/' + chartIndex; };
})();
