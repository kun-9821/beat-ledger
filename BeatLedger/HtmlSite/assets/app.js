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
