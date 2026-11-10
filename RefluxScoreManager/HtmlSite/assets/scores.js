/* 曲スコア一覧 tab: the folder tree of a play side on the left, the charts of the selected folder on the right (my scores only) */
(function () {
  'use strict';
  var RSM = window.RSM, $ = RSM.$;
  var COLS = ['title', 'artist', 'bpm', 'series', 'type', 'level', 'rate', 'mark', 'djLevel', 'ex', 'count', 'pg', 'gr', 'miss', 'bad', 'poor', 'djp', 'sdjp']
    .map(function (k) { return RSM.col[k]; });
  var state = { side: 'SP', sel: '', open: {}, sort: -1, desc: false };

  /* First view: the last folder of the first group (the highest level) */
  function defaultFolder() {
    var g = RSM.groups[0];
    if (!g) { return ''; }
    state.open[g.id] = true;
    return g.folders.length ? 'f' + g.folders[g.folders.length - 1].id : 'g' + g.id;
  }

  function render() {
    RSM.seg($('sl-side'), state.side, function (v) { state.side = v; render(); });
    RSM.folderTree($('sl-tree'), state.side, state, function (k) { state.sel = k; render(); });
    var all = RSM.chartsOf(state.sel, state.side);
    var text = $('sl-search').value.trim().toLowerCase();
    var rows = text ? all.filter(function (r) { return r.title.toLowerCase().indexOf(text) >= 0 || r.artist.toLowerCase().indexOf(text) >= 0; }) : all;
    if (state.sort < 0) { rows = rows.slice().sort(RSM.byTitle); }
    RSM.table($('sl-list'), COLS, rows, state, render, RSM.dimRow);
    $('sl-empty').hidden = rows.length > 0;
    $('sl-empty').textContent = state.sel ? '該当する譜面はありません。' : '左のフォルダを選択してください。';
    $('sl-summary').textContent = state.sel
      ? state.side + ' ' + RSM.folderLabel(state.sel) + ': ' + rows.length + ' 譜面' + (text ? '（' + all.length + ' 譜面のうち「' + text + '」を含むもの）' : '')
        + '　DJ POINT の * は曲の DJ POINT になっている譜面'
      : '';
    RSM.setHash(['scores', state.side, state.sel]);
  }

  $('sl-search').addEventListener('input', render);

  /* #scores/SP/f12 */
  RSM.tabs.scores = {
    show: function (args) {
      if (args[0] === 'SP' || args[0] === 'DP') { state.side = args[0]; }
      var f = args[1] && RSM.findFolder(args[1]);
      state.sel = f ? args[1] : state.sel || defaultFolder();
      if (f) { state.open[f.group.id] = true; }
      render();
    }
  };
})();
