/* 自己ベスト更新 (static export of the client's tab). The data is window.PB_DATA from data.js */
(function () {
  'use strict';
  var D = window.PB_DATA || { meta: {}, updates: [] };
  var rows = D.updates;
  var $ = function (id) { return document.getElementById(id); };
  var WD = ['日', '月', '火', '水', '木', '金', '土'];

  function esc(s) {
    return String(s == null ? '' : s).replace(/[&<>"']/g, function (c) {
      return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
    });
  }

  rows.forEach(function (r, i) {
    r.i = i;
    r.day = r.t.slice(0, 10);
    r.ym = r.t.slice(0, 7);
    r.y = r.t.slice(0, 4);
  });

  /* Columns: header, class, cell html, sort key */
  var COLS = [
    { h: '時刻', key: function (r) { return r.t; }, html: function (r) { return esc(r.t.slice(11)); } },
    { h: '画像', cls: 'c', key: function (r) { return r.img ? 1 : 0; },
      html: function (r) { return r.img ? '<button type="button" class="shot" data-i="' + r.i + '">表示</button>' : ''; } },
    { h: '曲名', cls: 'title', key: function (r) { return r.ti; }, html: function (r) { return '<span title="' + esc(r.ti) + '">' + esc(r.ti) + '</span>'; } },
    { h: '譜面', key: function (r) { return r.df; }, html: function (r) { return esc(r.df); } },
    { h: 'Lv', cls: 'r', key: function (r) { return r.lv == null ? -1 : r.lv; }, html: function (r) { return esc(r.lv); } },
    { h: 'クリアランプ', key: function (r) { return r.lr; }, html: function (r) { return esc(r.lt); },
      td: function (r) { return r.lf ? 'upd lamp-' + r.nl : ''; } },
    { h: 'DJ LEVEL', key: function (r) { return r.gi; }, html: function (r) { return esc(r.gt); },
      td: function (r) { return 'grade' + (r.gf ? ' upd' : ''); } },
    { h: 'EXスコア', cls: 'r', key: function (r) { return r.ex == null ? -1 : r.ex; }, html: function (r) { return esc(r.et); },
      td: function (r) { return 'ex' + (r.ef ? ' upd' : ''); } },
    { h: 'ミス', cls: 'r', key: function (r) { return r.ms == null ? 1e9 : r.ms; }, html: function (r) { return esc(r.mt); },
      td: function (r) { return 'miss' + (r.mf ? ' upd' : ''); } },
    { h: '更新内容', key: function (r) { return r.kd; }, html: function (r) { return esc(r.kd); } },
    { h: '比較元', key: function (r) { return r.bs; }, html: function (r) { return esc(r.bs); } },
    { h: 'オプション', key: function (r) { return r.op; }, html: function (r) { return esc(r.op); } }
  ];

  var state = { period: '', sort: 0, desc: true, open: {} };
  var shown = [];

  /* Header */
  var m = D.meta || {};
  $('title').textContent = m.title || '自己ベスト更新';
  var info = [];
  if (m.player) { info.push(m.player); }
  if (m.lastPlay) { info.push('最終プレー ' + m.lastPlay); }
  info.push(m.baseline ? '基準: ' + m.baseline + ' 時点のスコア' : '基準なし（記録より前の自己ベストは不明）');
  $('meta').textContent = info.join('　/　');

  function filtered() {
    var side = $('side').value, text = $('search').value.trim().toLowerCase();
    var kl = $('kLamp').checked, kg = $('kGrade').checked, ke = $('kEx').checked, km = $('kMiss').checked, kf = $('kFirst').checked;
    return rows.filter(function (r) {
      return (kf || !r.f)
        && ((kl && r.lf) || (kg && r.gf) || (ke && r.ef) || (km && r.mf))
        && (!side || r.df.indexOf(side) === 0)
        && (!text || r.ti.toLowerCase().indexOf(text) >= 0);
    });
  }

  function inPeriod(r) {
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
      h += '<li><div class="node"><button type="button" class="tw" data-y="' + y + '" aria-expanded="' + open + '">' + (open ? '▼' : '▶') + '</button>'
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
    $('tree').innerHTML = h + '</ul></li></ul>';
  }

  function renderHead() {
    $('list').tHead.innerHTML = '<tr>' + COLS.map(function (c, i) {
      var arrow = state.sort === i ? ' <span class="arrow">' + (state.desc ? '▼' : '▲') + '</span>' : '';
      return '<th data-c="' + i + '"' + (c.cls === 'r' || c.cls === 'c' ? ' class="' + c.cls + '"' : '') + '>' + c.h + arrow + '</th>';
    }).join('') + '</tr>';
  }

  /* The updates of the selected period, grouped by day (newest first), sorted by the column within a day */
  function renderList(list) {
    var rowsIn = list.filter(inPeriod);
    var col = COLS[state.sort], dir = state.desc ? -1 : 1;
    var days = {}, dayOrder = [];
    rowsIn.forEach(function (r) {
      if (!days[r.day]) { days[r.day] = []; dayOrder.push(r.day); }
      days[r.day].push(r);
    });
    dayOrder.sort().reverse();
    shown = [];
    var h = '';
    dayOrder.forEach(function (d) {
      var g = days[d];
      g.sort(function (a, b) {
        var x = col.key(a), y = col.key(b);
        var c = x < y ? -1 : x > y ? 1 : 0;
        if (c === 0) { c = a.t < b.t ? -1 : a.t > b.t ? 1 : 0; }
        return c * dir;
      });
      var parts = [], n;
      if ((n = count(g, 'lf'))) { parts.push('ランプ ' + n); }
      if ((n = count(g, 'gf'))) { parts.push('DJレベル ' + n); }
      if ((n = count(g, 'ef'))) { parts.push('スコア ' + n); }
      if ((n = count(g, 'mf'))) { parts.push('ミス ' + n); }
      var date = new Date(Number(d.slice(0, 4)), Number(d.slice(5, 7)) - 1, Number(d.slice(8, 10)));
      h += '<tr class="day"><td colspan="' + COLS.length + '">' + d.replace(/-/g, '/') + '（' + WD[date.getDay()] + '）　'
        + g.length + ' 譜面　' + parts.join(' / ') + '</td></tr>';
      g.forEach(function (r) {
        shown.push(r);
        h += '<tr>' + COLS.map(function (c) {
          var cls = [c.cls || '', c.td ? c.td(r) : ''].join(' ').trim();
          return '<td' + (cls ? ' class="' + cls + '"' : '') + '>' + c.html(r) + '</td>';
        }).join('') + '</tr>';
      });
    });
    $('list').tBodies[0].innerHTML = h;
    $('empty').hidden = rowsIn.length > 0;
    var charts = {};
    rowsIn.forEach(function (r) { charts[r.ti + '\t' + r.df] = 1; });
    $('summary').textContent = rowsIn.length + ' 件（' + Object.keys(charts).length + ' 譜面・' + dayOrder.length + ' 日）'
      + '　ランプ ' + count(rowsIn, 'lf') + '・DJレベル ' + count(rowsIn, 'gf') + '・スコア ' + count(rowsIn, 'ef') + '・ミス ' + count(rowsIn, 'mf')
      + '　比較元: ゲーム＝プレー直前のゲームの自己ベスト／基準＝取り込んだ基準のスコア／履歴＝それまでのプレー';
  }

  function count(list, flag) {
    var n = 0;
    list.forEach(function (r) { if (r[flag]) { n++; } });
    return n;
  }

  function render() {
    var list = filtered();
    renderTree(list);
    renderHead();
    renderList(list);
  }

  /* The selected period is kept in the URL (#2026-11), so a month can be linked */
  function readHash() {
    var h = decodeURIComponent(location.hash.slice(1));
    state.period = /^\d{4}(-\d{2})?$/.test(h) ? h : '';
    if (state.period) { state.open[state.period.slice(0, 4)] = true; }
  }

  $('tree').addEventListener('click', function (e) {
    var t = e.target.closest('button');
    if (!t) { return; }
    if (t.dataset.y) {
      state.open[t.dataset.y] = !state.open[t.dataset.y];
      renderTree(filtered());
      return;
    }
    if (t.dataset.p !== undefined) {
      state.period = t.dataset.p;
      history.replaceState(null, '', state.period ? '#' + state.period : location.pathname + location.search);
      render();
    }
  });
  $('list').tHead.addEventListener('click', function (e) {
    var th = e.target.closest('th');
    if (!th) { return; }
    var c = Number(th.dataset.c);
    state.desc = state.sort === c ? !state.desc : c === 0;
    state.sort = c;
    renderHead();
    renderList(filtered());
  });
  ['side', 'kLamp', 'kGrade', 'kEx', 'kMiss', 'kFirst'].forEach(function (id) { $(id).addEventListener('change', render); });
  $('search').addEventListener('input', render);
  window.addEventListener('hashchange', function () { readHash(); render(); });

  /* Result screen images: the shown rows that have one, in the order shown */
  var lb = { list: [], pos: 0 };
  function openImage(i) {
    lb.list = shown.filter(function (r) { return r.img; });
    lb.pos = Math.max(0, lb.list.findIndex(function (r) { return r.i === i; }));
    $('lightbox').hidden = false;
    showImage();
  }
  function showImage() {
    var r = lb.list[lb.pos];
    if (!r) { return; }
    $('lbImg').src = r.img;
    $('lbImg').alt = r.ti + ' [' + r.df + ']';
    $('lbCaption').textContent = r.t.replace(/-/g, '/') + '　' + r.ti + ' [' + r.df + ']　' + r.lt + '　EX ' + r.et + '　(' + (lb.pos + 1) + '/' + lb.list.length + ')';
    $('lbPrev').disabled = lb.pos === 0;
    $('lbNext').disabled = lb.pos >= lb.list.length - 1;
  }
  function move(d) {
    var p = lb.pos + d;
    if (p >= 0 && p < lb.list.length) { lb.pos = p; showImage(); }
  }
  function closeImage() {
    $('lightbox').hidden = true;
    $('lbImg').removeAttribute('src');
  }
  $('list').tBodies[0].addEventListener('click', function (e) {
    var b = e.target.closest('.shot');
    if (b) { openImage(Number(b.dataset.i)); }
  });
  $('lbPrev').addEventListener('click', function () { move(-1); });
  $('lbNext').addEventListener('click', function () { move(1); });
  $('lbClose').addEventListener('click', closeImage);
  $('lightbox').addEventListener('click', function (e) { if (e.target === this || e.target.classList.contains('lb-image')) { closeImage(); } });
  document.addEventListener('keydown', function (e) {
    if ($('lightbox').hidden) { return; }
    if (e.key === 'Escape') { closeImage(); }
    else if (e.key === 'ArrowLeft') { move(-1); }
    else if (e.key === 'ArrowRight') { move(1); }
  });

  readHash();
  render();
})();
