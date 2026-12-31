// The microphone and the voices of friends in the browser. The browser takes away echo and noise by itself.
// Sound goes through two small workers: one makes the microphone's sound small (12,000 numbers a second), and one per
// friend plays what arrives and evens out messages that come late.
mergeInto(LibraryManager.library, {
  $voice: {
    // 0 off, 1 asking, 2 on, 3 not possible
    state: 0, stream: null, source: null, worker: null, frames: [], speakers: {}, loading: null, turn: 0,
    code: 'class In extends AudioWorkletProcessor{constructor(){super();this.o=new Float32Array(480);this.n=0;this.s=0;this.c=0;this.t=0}' +
      'process(i){const a=i[0][0];if(a)for(const x of a){this.s+=x;this.c++;this.t+=12000/sampleRate;if(this.t>=1){this.t-=1;this.o[this.n++]=this.s/this.c;this.s=this.c=0;' +
      'if(this.n===480){this.port.postMessage(this.o.slice());this.n=0}}}return true}}' +
      'class Out extends AudioWorkletProcessor{constructor(){super();this.r=new Float32Array(12000);this.a=0;this.w=0;this.p=false;this.on=true;this.port.onmessage=e=>{' +
      'if(!e.data){this.on=false;return}for(const x of e.data)this.r[this.w++%12000]=x;if(this.w-this.a>6000)this.a=this.w-1500}}' +
      'process(i,o){const b=o[0][0];if(!this.p&&this.w-this.a>=1400)this.p=true;for(let k=0;k<b.length;k++){if(this.p&&this.w-this.a>=2){const f=Math.floor(this.a),d=this.a-f;' +
      'b[k]=this.r[f%12000]*(1-d)+this.r[(f+1)%12000]*d;this.a+=12000/sampleRate}else{this.p=false;b[k]=0}}return this.on}}' +
      'registerProcessor("snow-in",In);registerProcessor("snow-out",Out)',
    load: function () {
      if (voice.loading) return voice.loading;
      var context = WEBAudio.audioContext;
      if (!context || !context.audioWorklet) return Promise.reject(new Error('no worklet'));
      var url = URL.createObjectURL(new Blob([voice.code], { type: 'text/javascript' }));
      voice.loading = context.audioWorklet.addModule(url).then(function () { voice.ready = true; URL.revokeObjectURL(url); });
      voice.loading.catch(function () { voice.loading = null; });
      return voice.loading;
    },
    close: function () {
      voice.turn++;
      if (voice.source) voice.source.disconnect();
      if (voice.worker) voice.worker.disconnect();
      // The light of the camera or microphone goes off only when the track stops.
      if (voice.stream) voice.stream.getTracks().forEach(function (t) { t.stop(); });
      voice.stream = voice.source = voice.worker = null;
      voice.frames = [];
      voice.state = 0;
    }
  },
  $voice__deps: ['$WEBAudio'],

  VoicePrepare__deps: ['$voice', '$WEBAudio'],
  VoicePrepare: function () { voice.load().catch(function () { }); },

  VoiceOpen__deps: ['$voice', '$WEBAudio'],
  VoiceOpen: function () {
    voice.close();
    voice.state = 1;
    var turn = voice.turn;
    (async function () {
      await voice.load();
      var stream = await navigator.mediaDevices.getUserMedia({ audio: { echoCancellation: true, noiseSuppression: true, autoGainControl: true } });
      // Switched off again while the browser was still asking.
      if (turn !== voice.turn) { stream.getTracks().forEach(function (t) { t.stop(); }); return; }
      var context = WEBAudio.audioContext, quiet = context.createGain();
      quiet.gain.value = 0;
      voice.stream = stream;
      voice.source = context.createMediaStreamSource(stream);
      voice.worker = new AudioWorkletNode(context, 'snow-in', { numberOfInputs: 1, numberOfOutputs: 1, channelCount: 1, channelCountMode: 'explicit' });
      voice.worker.port.onmessage = function (e) { if (voice.frames.push(e.data) > 12) voice.frames.shift(); };
      voice.source.connect(voice.worker).connect(quiet).connect(context.destination);
      stream.getTracks()[0].onended = function () { if (turn === voice.turn) { voice.close(); voice.state = 3; } };
      voice.state = 2;
    })().catch(function (e) {
      if (turn !== voice.turn) return;
      console.log('Microphone: ' + e.name);
      voice.close();
      voice.state = 3;
    });
  },

  VoiceClose__deps: ['$voice'],
  VoiceClose: function () { voice.close(); },

  VoiceState__deps: ['$voice'],
  VoiceState: function () { return voice.state; },

  VoiceRead__deps: ['$voice'],
  VoiceRead: function (at) {
    if (!voice.frames.length) return 0;
    HEAPF32.set(voice.frames.shift(), at >> 2);
    return 1;
  },

  VoiceHear__deps: ['$voice', '$WEBAudio'],
  VoiceHear: function (who, at, count) {
    if (!voice.ready) { voice.load().catch(function () { }); return; }
    var speaker = voice.speakers[who], context = WEBAudio.audioContext;
    if (!speaker) {
      speaker = voice.speakers[who] = {
        worker: new AudioWorkletNode(context, 'snow-out', { numberOfInputs: 0, numberOfOutputs: 1, outputChannelCount: [1] }),
        soft: context.createBiquadFilter(), side: context.createStereoPanner(), gain: context.createGain()
      };
      speaker.soft.type = 'lowpass';
      speaker.soft.frequency.value = 5500;
      speaker.gain.gain.value = 0;
      speaker.worker.connect(speaker.soft).connect(speaker.side).connect(speaker.gain).connect(context.destination);
    }
    speaker.worker.port.postMessage(HEAPF32.slice(at >> 2, (at >> 2) + count));
  },

  VoicePlace__deps: ['$voice', '$WEBAudio'],
  VoicePlace: function (who, side, volume) {
    var speaker = voice.speakers[who];
    if (!speaker) return;
    var now = WEBAudio.audioContext.currentTime;
    speaker.side.pan.setTargetAtTime(side, now, 0.05);
    speaker.gain.gain.setTargetAtTime(volume, now, 0.05);
  },

  VoiceForget__deps: ['$voice'],
  VoiceForget: function () {
    Object.values(voice.speakers).forEach(function (s) { s.worker.port.postMessage(null); s.gain.disconnect(); });
    voice.speakers = {};
  }
});
