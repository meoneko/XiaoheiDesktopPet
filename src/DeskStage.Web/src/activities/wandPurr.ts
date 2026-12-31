let audio: AudioContext | undefined;

// The purr of a catch, made in code. The engine's own sounds are not bundled.
export function playPurr(volume: number) {
  if (volume <= 0) {
    return;
  }
  audio ??= new AudioContext();
  const now = audio.currentTime;
  const tone = audio.createOscillator();
  tone.type = 'sawtooth';
  tone.frequency.value = 55;
  const soften = audio.createBiquadFilter();
  soften.type = 'lowpass';
  soften.frequency.value = 240;
  const level = audio.createGain();
  level.gain.setValueAtTime(0, now);
  level.gain.linearRampToValueAtTime(volume * 0.4, now + 0.15);
  level.gain.linearRampToValueAtTime(0, now + 1.1);
  // The rolling of a purr: the loudness beats about 24 times a second.
  const beat = audio.createOscillator();
  beat.frequency.value = 24;
  const depth = audio.createGain();
  depth.gain.value = volume * 0.3;
  beat.connect(depth).connect(level.gain);
  tone.connect(soften).connect(level).connect(audio.destination);
  for (const source of [tone, beat]) {
    source.start(now);
    source.stop(now + 1.1);
  }
}
