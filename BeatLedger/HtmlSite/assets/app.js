/* The page: header, tab switching and the address (#<tab>/...). Loaded last */
(function () {
  'use strict';
  var RSM = window.RSM, $ = RSM.$;
  var M = window.RSM_META || {};
  /* The tabs the export has (プレー履歴 is left out when not exported) */
  var TABS = ['scores', 'pb', 'plays', 'stats', 'ac'].filter(function (t) { return RSM.tabs[t]; });
  var DEFAULT_TAB = 'pb';

  /* A phone has the header on one line: 「INFINITAS DJ 名前 2026/12/15 時点」, and a tap on the DJ name copies the INFINITAS ID */
  var title = M.title || 'INFINITAS スコア';
  $('title').innerHTML = RSM.esc(title).replace(/ スコア$/, '<span class="wide-only"> スコア</span>');
  $('dj').textContent = M.djName ? 'DJ ' + M.djName : '';
  /* The dan grades as chips next to the name (a phone wraps them below together when the line is full) */
  $('dans').innerHTML = (M.dans || []).map(function (d) {
    var tier = d[1] === 18 ? 'kaiden' : d[1] === 17 ? 'chuden' : d[1] >= 7 ? 'rank' : 'kyu';
    return '<span class="dan ' + tier + '" title="' + RSM.esc(d[0] + ' 段位: ' + d[2]) + '">' + RSM.esc(d[0] + d[2]) + '</span>';
  }).join('');
  var wideMeta = [M.pref, M.player, M.lastPlay ? '最終プレー ' + M.lastPlay : ''].filter(Boolean).join('　/　');
  var narrowMeta = [M.djName ? '' : M.player, M.lastPlay ? M.lastPlay + '時点' : ''].filter(Boolean).join('　');
  $('meta').innerHTML = '<span class="wide-only">' + RSM.esc(wideMeta) + '</span><span class="narrow-only">' + RSM.esc(narrowMeta) + '</span>';
  if (M.djName && M.player) {
    $('dj').classList.add('idcopy');
    $('dj').title = 'タップで INFINITAS ID（' + M.player + '）をコピー';
    $('dj').addEventListener('click', function () {
      RSM.copyText(M.player, function (ok) { RSM.toast(ok ? 'INFINITAS ID ' + M.player + ' をコピーしました' : 'INFINITAS ID: ' + M.player); });
    });
  }

  /* DOUBLE BATTLE's checkbox: in the header before the ⓘ, on a phone at the right end of the tabs' row (the header has the dan chips) */
  var narrow = window.matchMedia('(max-width: 760px)');
  function placeDb() {
    var t = $('db-toggle');
    if (narrow.matches) { $('tabs').appendChild(t); } else { $('about').parentNode.insertBefore(t, $('about')); }
  }
  placeDb();
  if (narrow.addEventListener) { narrow.addEventListener('change', placeDb); } else if (narrow.addListener) { narrow.addListener(placeDb); }

  /* The bar between the folder/period tree and the list: dragged to change the tree's width, kept per tab in the viewer's browser
     (wide screens only; a double click goes back to the first width) */
  ['sl-tree', 'pb-tree', 'pl-tree', 'ac-tree'].forEach(function (id) {
    if (!$(id)) { return; }
    var tree = $(id), key = 'rsm.tree.' + id, bar = document.createElement('div');
    bar.className = 'treesplit';
    bar.title = 'ドラッグで幅を変えます（ダブルクリックで元に戻す）';
    tree.parentNode.insertBefore(bar, tree.nextSibling);
    function apply(w) { if (w) { tree.style.setProperty('--tree-w', w + 'px'); } else { tree.style.removeProperty('--tree-w'); } }
    try { apply(parseInt(localStorage.getItem(key), 10) || 0); } catch (e) { }
    var dragging = false, w = 0;
    bar.addEventListener('pointerdown', function (e) {
      if (e.button !== 0) { return; }
      dragging = true; bar.setPointerCapture(e.pointerId); bar.classList.add('drag'); e.preventDefault();
    });
    bar.addEventListener('pointermove', function (e) {
      if (!dragging) { return; }
      var rect = tree.parentNode.getBoundingClientRect();
      w = Math.round(Math.max(120, Math.min(rect.width * 0.6, e.clientX - tree.getBoundingClientRect().left)));
      apply(w);
    });
    function end() {
      if (!dragging) { return; }
      dragging = false; bar.classList.remove('drag');
      try { if (w) { localStorage.setItem(key, String(w)); } } catch (e) { }
    }
    bar.addEventListener('pointerup', end);
    bar.addEventListener('pointercancel', end);
    bar.addEventListener('dblclick', function () { w = 0; apply(0); try { localStorage.removeItem(key); } catch (e) { } });
  });

  /* 曲スコア一覧・統計・AC比較: 🔗 at the right of the filters copies the link to the view shown (the address) */
  ['scores', 'stats', 'ac'].forEach(function (t) {
    var filters = $('tab-' + t) && $('tab-' + t).querySelector('.filters');
    if (!filters) { return; }
    var b = document.createElement('button');
    b.type = 'button';
    b.className = 'more pagelink';
    b.textContent = '🔗';
    b.title = '今の表示へのリンクをコピー';
    b.setAttribute('aria-label', '今の表示へのリンクをコピー');
    b.addEventListener('click', function () {
      RSM.copyText(location.href, function (ok) {
        RSM.toast(ok ? 'この表示へのリンクをコピーしました' : 'コピーできませんでした。アドレス欄の URL がこの表示へのリンクです');
      });
    });
    filters.appendChild(b);
  });

  var current = null;
  function route() {
    var parts = decodeURIComponent(location.hash.slice(1)).split('/');
    var tab = parts[0];
    /* The first version's address: #2026-11 */
    if (/^\d{4}(-\d{2})?$/.test(tab)) { parts = ['pb', tab]; tab = 'pb'; }
    if (TABS.indexOf(tab) < 0) { tab = DEFAULT_TAB; parts = [tab]; }
    /* A tab left (the 自己ベスト更新 view of several puts the image viewer back) */
    if (current && current !== tab && RSM.tabs[current].hide) { RSM.tabs[current].hide(); }
    TABS.forEach(function (t) { $('tab-' + t).hidden = t !== tab; });
    Array.prototype.forEach.call($('tabs').querySelectorAll('button'), function (b) { b.classList.toggle('sel', b.dataset.tab === tab); });
    current = tab;
    RSM.tabs[tab].show(parts.slice(1));
  }
  $('tabs').addEventListener('click', function (e) {
    var b = e.target.closest('button');
    if (b && b.dataset.tab !== current) { location.hash = b.dataset.tab; }
  });
  window.addEventListener('hashchange', route);
  route();
})();
