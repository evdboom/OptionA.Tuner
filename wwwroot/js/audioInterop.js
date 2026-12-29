let audioContext = null;
let analyser = null;
let mediaStream = null;
let timerId = null;
let workletNode = null;
let pitchWorker = null;
let dotNetHelper = null;
let isRunning = false;
let workerBusy = false;
let noiseFloorRms = 0.01;
let wakeLockSentinel = null;
let visibilityHandlerAttached = false;

// ~30 fps throttle interval (used by AnalyserNode fallback only)
const TICK_INTERVAL_MS = 33;

function sendBuffer(floatBuffer) {
    if (!pitchWorker || !audioContext || workerBusy) return;

    workerBusy = true;
    pitchWorker.postMessage({
        samples: floatBuffer,
        sampleRate: audioContext.sampleRate,
        noiseFloorRms
    }, [floatBuffer.buffer]);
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

export async function startMicrophone(objRef, initialNoiseFloorRms) {
    dotNetHelper = objRef;
    noiseFloorRms = initialNoiseFloorRms;
    pitchWorker = new Worker('./js/pitchWorker.js');
    pitchWorker.onmessage = (event) => {
        workerBusy = false;
        if (!isRunning || !dotNetHelper) return;
        if (event.data.error) {
            console.error('Pitch worker error:', event.data.error);
            return;
        }

        dotNetHelper.invokeMethodAsync('ReceivePitch', event.data.frequency);
    };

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
        pitchWorker?.terminate();
        pitchWorker = null;
        mediaStream?.getTracks().forEach(track => track.stop());
        mediaStream = null;
        audioContext?.close();
        audioContext = null;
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

export async function setNoiseFloor(value) {
    noiseFloorRms = value;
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

    if (pitchWorker) {
        pitchWorker.terminate();
        pitchWorker = null;
    }
    workerBusy = false;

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
