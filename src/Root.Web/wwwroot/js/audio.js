// audio.js — Hệ thống hiệu ứng âm thanh (Web Audio API dựng sẵn 0ms) & hỗ trợ nhạc nền (BGM) cho Root Web Game.
// Tự động ưu tiên phát file custom trong wwwroot/audio/sfx/<name>.mp3 nếu có, nếu chưa có sẽ dùng âm thanh tổng hợp Web Audio API.

let actx = null;
let noiseBuf = null;
let muted = localStorage.getItem('root_audio_muted') === '1';
let sfxVol = 0.55;
let bgmVol = 0.32;
let bgmAudio = null;
let currentBgmTrack = null;
const customSfxAvailable = new Map();

function ensureCtx() {
    if (muted) return null;
    if (!actx) {
        const Ctx = window.AudioContext || window.webkitAudioContext;
        if (!Ctx) return null;
        actx = new Ctx();
    }
    if (actx.state === 'suspended') {
        actx.resume().catch(() => {});
    }
    if (!noiseBuf && actx) {
        const len = actx.sampleRate * 0.5;
        noiseBuf = actx.createBuffer(1, len, actx.sampleRate);
        const data = noiseBuf.getChannelData(0);
        for (let i = 0; i < len; i++) data[i] = Math.random() * 2 - 1;
    }
    return actx;
}

function tone(c, type, freqStart, freqEnd, startOffset, dur, gainPeak) {
    const t0 = c.currentTime + startOffset;
    const osc = c.createOscillator();
    const g = c.createGain();
    osc.type = type;
    osc.frequency.setValueAtTime(freqStart, t0);
    if (freqEnd !== freqStart) {
        osc.frequency.exponentialRampToValueAtTime(Math.max(20, freqEnd), t0 + dur);
    }
    g.gain.setValueAtTime(0.0001, t0);
    g.gain.linearRampToValueAtTime(gainPeak * sfxVol, t0 + 0.012);
    g.gain.exponentialRampToValueAtTime(0.0001, t0 + dur);
    osc.connect(g).connect(c.destination);
    osc.start(t0);
    osc.stop(t0 + dur + 0.02);
}

function noiseBurst(c, filterType, freq, q, startOffset, dur, gainPeak) {
    if (!noiseBuf) return;
    const t0 = c.currentTime + startOffset;
    const src = c.createBufferSource();
    src.buffer = noiseBuf;
    const flt = c.createBiquadFilter();
    flt.type = filterType;
    flt.frequency.setValueAtTime(freq, t0);
    flt.Q.value = q;
    const g = c.createGain();
    g.gain.setValueAtTime(0.0001, t0);
    g.gain.linearRampToValueAtTime(gainPeak * sfxVol, t0 + 0.01);
    g.gain.exponentialRampToValueAtTime(0.0001, t0 + dur);
    src.connect(flt).connect(g).connect(c.destination);
    src.start(t0);
    src.stop(t0 + Math.min(dur + 0.02, 0.48));
}

function synthSfx(name) {
    const c = ensureCtx();
    if (!c) return;

    switch (name) {
        case 'click':
            tone(c, 'triangle', 460, 220, 0, 0.055, 0.28);
            break;

        case 'card':
            noiseBurst(c, 'bandpass', 2400, 1.8, 0, 0.07, 0.28);
            tone(c, 'sine', 520, 740, 0.01, 0.06, 0.10);
            break;

        case 'move':
            noiseBurst(c, 'lowpass', 420, 1.2, 0.00, 0.06, 0.30);
            noiseBurst(c, 'lowpass', 380, 1.2, 0.09, 0.06, 0.26);
            noiseBurst(c, 'lowpass', 410, 1.2, 0.18, 0.07, 0.24);
            break;

        case 'build':
            tone(c, 'triangle', 170, 75, 0.00, 0.09, 0.45);
            noiseBurst(c, 'bandpass', 950, 2.0, 0.00, 0.05, 0.25);
            tone(c, 'triangle', 210, 95, 0.11, 0.09, 0.40);
            break;

        case 'craft':
            tone(c, 'triangle', 1120, 880, 0.00, 0.28, 0.35);
            tone(c, 'sine', 1680, 1660, 0.00, 0.32, 0.24);
            noiseBurst(c, 'highpass', 2600, 1.0, 0.00, 0.06, 0.28);
            break;

        case 'combat_start':
            noiseBurst(c, 'highpass', 3200, 3.0, 0.00, 0.16, 0.32);
            tone(c, 'sawtooth', 220, 293.66, 0.04, 0.22, 0.14);
            break;

        case 'dice':
            for (let i = 0; i < 4; i++) {
                const off = i * 0.075;
                tone(c, 'square', 320 + i * 55, 190, off, 0.045, 0.18);
                noiseBurst(c, 'bandpass', 1700, 2.4, off, 0.04, 0.22);
            }
            break;

        case 'hit':
            tone(c, 'sawtooth', 150, 48, 0.00, 0.14, 0.42);
            noiseBurst(c, 'lowpass', 1200, 1.2, 0.00, 0.11, 0.45);
            break;

        case 'vp':
            tone(c, 'triangle', 523.25, 523.25, 0.00, 0.12, 0.26);
            tone(c, 'triangle', 659.25, 659.25, 0.08, 0.13, 0.26);
            tone(c, 'triangle', 783.99, 783.99, 0.16, 0.22, 0.30);
            break;

        case 'phase_birdsong':
            tone(c, 'sine', 880, 1320, 0.00, 0.09, 0.16);
            tone(c, 'sine', 1175, 1568, 0.10, 0.11, 0.15);
            break;

        case 'phase_daylight':
            tone(c, 'triangle', 392, 440, 0.00, 0.16, 0.18);
            tone(c, 'triangle', 587.33, 587.33, 0.08, 0.20, 0.18);
            break;

        case 'phase_evening':
            tone(c, 'sine', 349.23, 261.63, 0.00, 0.24, 0.20);
            noiseBurst(c, 'lowpass', 600, 1.5, 0.04, 0.18, 0.12);
            break;

        case 'mob':
            noiseBurst(c, 'bandpass', 720, 1.1, 0.00, 0.26, 0.34);
            tone(c, 'sawtooth', 130, 210, 0.02, 0.18, 0.18);
            break;

        case 'bomb':
            tone(c, 'sawtooth', 110, 32, 0.00, 0.32, 0.50);
            noiseBurst(c, 'lowpass', 520, 0.8, 0.00, 0.34, 0.55);
            break;

        case 'error':
            tone(c, 'sawtooth', 190, 125, 0.00, 0.14, 0.22);
            break;

        default:
            tone(c, 'triangle', 440, 330, 0, 0.06, 0.20);
            break;
    }
}

export function playSfx(name) {
    if (muted) return;
    const customFlag = customSfxAvailable.get(name);
    if (customFlag === true) {
        const a = new Audio(`audio/sfx/${name}.mp3`);
        a.volume = sfxVol;
        a.play().catch(() => synthSfx(name));
        return;
    }
    if (customFlag === undefined) {
        customSfxAvailable.set(name, false);
        fetch(`audio/sfx/${name}.mp3`, { method: 'HEAD' })
            .then(r => { if (r.ok) customSfxAvailable.set(name, true); })
            .catch(() => {});
    }
    synthSfx(name);
}

export function playBgm(trackName) {
    if (!trackName || currentBgmTrack === trackName) return;
    currentBgmTrack = trackName;
    if (bgmAudio) {
        bgmAudio.pause();
        bgmAudio = null;
    }
    if (muted) return;
    const url = `audio/bgm/${trackName}.mp3`;
    fetch(url, { method: 'HEAD' })
        .then(r => {
            if (!r.ok || currentBgmTrack !== trackName || muted) return;
            const a = new Audio(url);
            a.loop = true;
            a.volume = bgmVol;
            bgmAudio = a;
            a.play().catch(() => {});
        })
        .catch(() => {});
}

export function stopBgm() {
    currentBgmTrack = null;
    if (bgmAudio) {
        bgmAudio.pause();
        bgmAudio = null;
    }
}

export function setMuted(isMuted) {
    muted = !!isMuted;
    localStorage.setItem('root_audio_muted', muted ? '1' : '0');
    if (muted && bgmAudio) {
        bgmAudio.pause();
    } else if (!muted && currentBgmTrack) {
        const t = currentBgmTrack;
        currentBgmTrack = null;
        playBgm(t);
    }
    return muted;
}

export function isMuted() {
    return muted;
}
