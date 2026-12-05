// Browser glue for the WebGL build: WebSocket transport for the MQTT relay (Net/WsMqttLink.cs),
// flushing save files to IndexedDB, and reloading the page.
mergeInto(LibraryManager.library, {
  GadWsOpen: function (urlPtr) {
    var url = UTF8ToString(urlPtr);
    if (!window.gadWs) window.gadWs = { next: 1, socks: {} };
    var id = window.gadWs.next++;
    var s = { ws: null, state: 0, inbox: [] };
    window.gadWs.socks[id] = s;
    try {
      s.ws = new WebSocket(url, ['mqtt']);
      s.ws.binaryType = 'arraybuffer';
      s.ws.onopen = function () { s.state = 1; };
      s.ws.onmessage = function (e) { if (e.data instanceof ArrayBuffer) s.inbox.push(new Uint8Array(e.data)); };
      s.ws.onerror = function () { s.state = 2; };
      s.ws.onclose = function () { s.state = 2; };
    } catch (e) { s.state = 2; }
    return id;
  },
  GadWsState: function (id) {
    var s = window.gadWs && window.gadWs.socks[id];
    return s ? s.state : 2;
  },
  GadWsSend: function (id, ptr, length) {
    var s = window.gadWs && window.gadWs.socks[id];
    if (!s || s.state !== 1) return 0;
    try { s.ws.send(HEAPU8.slice(ptr, ptr + length)); return 1; } catch (e) { s.state = 2; return 0; }
  },
  // Copies queued incoming bytes into the C# buffer (starting at offset); returns how many.
  GadWsRecv: function (id, ptr, offset, max) {
    var s = window.gadWs && window.gadWs.socks[id];
    if (!s) return 0;
    var n = 0;
    while (s.inbox.length > 0 && n < max) {
      var m = s.inbox[0];
      var take = Math.min(m.length, max - n);
      HEAPU8.set(m.subarray(0, take), ptr + offset + n);
      n += take;
      if (take < m.length) { s.inbox[0] = m.subarray(take); break; }
      s.inbox.shift();
    }
    return n;
  },
  GadWsClose: function (id) {
    var s = window.gadWs && window.gadWs.socks[id];
    if (!s) return;
    try { if (s.ws) s.ws.close(); } catch (e) {}
    delete window.gadWs.socks[id];
  },
  GadSyncFs: function () {
    try { FS.syncfs(false, function (err) { if (err) console.warn('save sync failed', err); }); } catch (e) {}
  },
  GadReload: function () {
    window.location.reload();
  },
  GadGo: function (urlPtr) {
    window.location.href = UTF8ToString(urlPtr);
  },
  // 04.12 «Подхат»: choose a picture on the computer/phone; it comes back made smaller, as JPG base64.
  GadPickImage: function (goPtr, methodPtr) {
    var go = UTF8ToString(goPtr), method = UTF8ToString(methodPtr);
    var inp = document.createElement('input');
    inp.type = 'file'; inp.accept = 'image/*';
    inp.style.display = 'none';
    document.body.appendChild(inp);
    var answered = false;
    function answer(v) { if (answered) return; answered = true; try { document.body.removeChild(inp); } catch (e) {} SendMessage(go, method, v); }
    inp.onchange = function () {
      var f = inp.files && inp.files[0];
      if (!f) { answer(''); return; }
      var url = URL.createObjectURL(f);
      var img = new Image();
      img.onload = function () {
        var k = Math.min(1, 1024 / Math.max(img.width, img.height));
        var c = document.createElement('canvas');
        c.width = Math.max(1, Math.round(img.width * k)); c.height = Math.max(1, Math.round(img.height * k));
        c.getContext('2d').drawImage(img, 0, 0, c.width, c.height);
        URL.revokeObjectURL(url);
        var d = c.toDataURL('image/jpeg', 0.88);
        answer('b64:' + d.substring(d.indexOf(',') + 1));
      };
      img.onerror = function () { answer(''); };
      img.src = url;
    };
    window.addEventListener('focus', function () { setTimeout(function () { if (!inp.files || inp.files.length === 0) answer(''); }, 1500); }, { once: true });
    inp.click();
  },
  // 04.12: a Chubrik photo goes to the person's pictures (downloaded as a file).
  GadDownload: function (namePtr, ptr, length) {
    var name = UTF8ToString(namePtr);
    var blob = new Blob([HEAPU8.slice(ptr, ptr + length)], { type: 'image/jpeg' });
    var a = document.createElement('a');
    a.href = URL.createObjectURL(blob); a.download = name;
    document.body.appendChild(a); a.click();
    setTimeout(function () { URL.revokeObjectURL(a.href); document.body.removeChild(a); }, 2000);
  },
});
