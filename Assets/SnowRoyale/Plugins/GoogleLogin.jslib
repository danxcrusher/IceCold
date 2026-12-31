// Google's own login button on the web page. It answers with a ticket that Unity checks. No password passes through the game.
mergeInto(LibraryManager.library, {
  $google_login: { answer: '', box: null },

  GoogleOpen__deps: ['$google_login'],
  GoogleOpen: function (clientId) {
    var id = UTF8ToString(clientId);
    google_login.answer = '';
    var box = google_login.box = document.createElement('div');
    box.style.cssText = 'position:fixed;inset:0;z-index:9;display:flex;flex-direction:column;gap:24px;align-items:center;justify-content:center;background:rgba(8,20,45,.85)';
    var spot = document.createElement('div'), back = document.createElement('button');
    back.textContent = 'Back';
    back.style.cssText = 'font:bold 18px system-ui;padding:10px 32px;border:0;border-radius:10px;background:#ff8c2e;color:#fff';
    back.onclick = function () { google_login.answer = 'closed'; };
    box.append(spot, back);
    document.body.appendChild(box);
    var show = function () {
      window.google.accounts.id.initialize({ client_id: id, callback: function (r) { google_login.answer = r.credential; } });
      window.google.accounts.id.renderButton(spot, { theme: 'filled_blue', size: 'large', shape: 'pill' });
    };
    if (window.google && window.google.accounts) { show(); return; }
    var script = document.createElement('script');
    script.src = 'https://accounts.google.com/gsi/client';
    script.onload = show;
    script.onerror = function () { google_login.answer = 'blocked'; };
    document.head.appendChild(script);
  },

  GoogleClose__deps: ['$google_login'],
  GoogleClose: function () {
    if (google_login.box) google_login.box.remove();
    google_login.box = null;
  },

  GoogleAnswer__deps: ['$google_login'],
  GoogleAnswer: function () {
    var size = lengthBytesUTF8(google_login.answer) + 1, at = _malloc(size);
    stringToUTF8(google_login.answer, at, size);
    return at;
  }
});
