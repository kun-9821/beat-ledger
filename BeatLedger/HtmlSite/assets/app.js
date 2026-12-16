/* The page: header, tab switching and the address (#<tab>/...). Loaded last */
(function () {
  'use strict';
  var RSM = window.RSM, $ = RSM.$;
  var M = window.RSM_META || {};
  var TABS = ['scores', 'pb', 'stats', 'ac'];
  var DEFAULT_TAB = 'pb';

  $('title').textContent = M.title || 'INFINITAS スコア';
  $('dj').textContent = M.djName ? 'DJ ' + M.djName : '';
  $('meta').textContent = [M.player, M.lastPlay ? '最終プレー ' + M.lastPlay : ''].filter(Boolean).join('　/　');

  /* The bar between the folder/period tree and the list: dragged to change the tree's width, kept per tab in the viewer's browser
     (wide screens only; a double click goes back to the first width) */
  ['sl-tree', 'pb-tree', 'ac-tree'].forEach(function (id) {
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

  var current = null;
  function route() {
    var parts = decodeURIComponent(location.hash.slice(1)).split('/');
    var tab = parts[0];
    /* The first version's address: #2026-11 */
    if (/^\d{4}(-\d{2})?$/.test(tab)) { parts = ['pb', tab]; tab = 'pb'; }
    if (TABS.indexOf(tab) < 0) { tab = DEFAULT_TAB; parts = [tab]; }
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
