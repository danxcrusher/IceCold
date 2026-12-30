// Measures how quickly some web addresses answer. Used by ServerFinder to find the closest place in the world.
mergeInto(LibraryManager.library, {
  $knocking: { best: [] },

  KnockStart__deps: ['$knocking'],
  KnockStart: function (urls, knocks) {
    var list = UTF8ToString(urls).split(' ');
    knocking.best = list.map(function () { return 0; });
    list.forEach(async function (url, index) {
      for (var i = 0; i < knocks; i++) {
        var from = performance.now();
        try {
          // We may not read the answer, and do not need to. No cookies and no address of our page are sent.
          await fetch(url, { mode: 'no-cors', cache: 'no-store', credentials: 'omit', referrerPolicy: 'no-referrer' });
        } catch (e) { continue; }
        var took = performance.now() - from;
        // The first knock also has to find the way and agree on a secret code, so it does not count.
        if (i > 0 && (!knocking.best[index] || took < knocking.best[index])) knocking.best[index] = took;
      }
    });
  },

  KnockResult__deps: ['$knocking'],
  KnockResult: function () {
    var text = knocking.best.map(function (t) { return t.toFixed(1); }).join(' ');
    var size = lengthBytesUTF8(text) + 1;
    var at = _malloc(size);
    stringToUTF8(text, at, size);
    return at;
  }
});
