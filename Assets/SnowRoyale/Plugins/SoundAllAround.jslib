// Lets the browser play sounds from every direction for headphones: also in front of you and behind you.
// Without it a browser only knows left and right. It costs a bit of work, so slow devices leave it off.
mergeInto(LibraryManager.library, {
  SoundAllAround__deps: ['$WEBAudio'],
  SoundAllAround: function (on) {
    if (!WEBAudio.audioContext) return;
    var model = on ? 'HRTF' : 'equalpower', context = WEBAudio.audioContext;
    Object.values(WEBAudio.audioInstances).forEach(function (one) { if (one.panner) one.panner.panningModel = model; });
    if (!context.plainPanner) context.plainPanner = context.createPanner.bind(context);
    context.createPanner = function () {
      var panner = context.plainPanner();
      panner.panningModel = model;
      return panner;
    };
  }
});
