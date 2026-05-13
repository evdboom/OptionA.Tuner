let audioContext = null;
let analyser = null;
let mediaStream = null;
let timerId = null;
let workletNode = null;
let dotNetHelper = null;
let isRunning = false;
let wakeLockSentinel = null;
let visibilityHandlerAttached = false;

// ~30 fps throttle interval (used by AnalyserNode fallback only)
const TICK_INTERVAL_MS = 33;

function sendBuffer(floatBuffer) {
    if (!dotNetHelper) return;
    const bytes = new Uint8Array(floatBuffer.buffer);
    dotNetHelper.invokeMethodAsync('ReceiveAudioData', bytes);
}

async function acquireWakeLock() {
    if (wakeLockSentinel || !('wakeLock' in navigator) || document.visibilityState !== 'visible') return;

    try {
        wakeLockSentinel = await navigator.wakeLock.request('screen');
        wakeLockSentinel.addEventListener('release', () => {
            wakeLockSentinel = null;
        }, { once: true });
    } catch (err) {
        console.warn('Wake lock not available:', err);
    }
}

async function releaseWakeLock() {
    if (!wakeLockSentinel) return;

    try {
        await wakeLockSentinel.release();
    } catch (err) {
        console.warn('Failed to release wake lock:', err);
    } finally {
        wakeLockSentinel = null;
    }
}

export async function startMicrophone(objRef) {
    dotNetHelper = objRef;

    try {
        mediaStream = await navigator.mediaDevices.getUserMedia({
            audio: {
                echoCancellation: false,
                noiseSuppression: false,
                autoGainControl: false
            }
        });

        audioContext = new AudioContext();

        if (audioContext.state === 'suspended') {
            await audioContext.resume();
        }

        const source = audioContext.createMediaStreamSource(mediaStream);

        // Prefer AudioWorklet (off main thread) with AnalyserNode fallback
        let useWorklet = false;
        if (audioContext.audioWorklet) {
            try {
                await audioContext.audioWorklet.addModule('js/pitchProcessor.js');
                useWorklet = true;
            } catch (e) {
                console.warn('AudioWorklet unavailable, falling back to AnalyserNode:', e);
            }
        }

        if (useWorklet) {
            workletNode = new AudioWorkletNode(audioContext, 'pitch-processor');
            source.connect(workletNode);
            workletNode.port.onmessage = (e) => {
                if (!isRunning) return;
                sendBuffer(e.data);
            };
        } else {
            analyser = audioContext.createAnalyser();
            analyser.fftSize = 4096;
            analyser.smoothingTimeConstant = 0;
            source.connect(analyser);
        }

        isRunning = true;
        await acquireWakeLock();

        if (!visibilityHandlerAttached) {
            document.addEventListener('visibilitychange', handleVisibilityChange);
            visibilityHandlerAttached = true;
        }

        // Only start the polling loop for the fallback path
        if (!useWorklet) {
            tick();
        }

        return audioContext.sampleRate;
    } catch (err) {
        console.error('Microphone access error:', err);
        throw err;
    }
}

function tick() {
    if (!isRunning || !analyser || !dotNetHelper) return;

    const buffer = new Float32Array(analyser.fftSize);
    analyser.getFloatTimeDomainData(buffer);
    sendBuffer(buffer);

    timerId = setTimeout(tick, TICK_INTERVAL_MS);
}

async function handleVisibilityChange() {
    if (!isRunning) return;

    if (document.visibilityState === 'visible') {
        await acquireWakeLock();
    }
}

export async function stopMicrophone() {
    isRunning = false;

    if (timerId) {
        clearTimeout(timerId);
        timerId = null;
    }

    if (workletNode) {
        workletNode.port.onmessage = null;
        workletNode.disconnect();
        workletNode = null;
    }

    if (mediaStream) {
        mediaStream.getTracks().forEach(track => track.stop());
        mediaStream = null;
    }

    if (audioContext) {
        audioContext.close();
        audioContext = null;
    }

    if (visibilityHandlerAttached) {
        document.removeEventListener('visibilitychange', handleVisibilityChange);
        visibilityHandlerAttached = false;
    }

    await releaseWakeLock();

    analyser = null;
    dotNetHelper = null;
}

export function isSupported() {
    return !!navigator.mediaDevices?.getUserMedia;
}
