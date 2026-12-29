const CLARITY_THRESHOLD = 0.80;

self.onmessage = (event) => {
    try {
        const { samples, sampleRate, noiseFloorRms } = event.data;
        const frequency = detectPitch(samples, sampleRate, noiseFloorRms);
        self.postMessage({ frequency });
    } catch (error) {
        self.postMessage({
            error: error instanceof Error ? error.message : String(error)
        });
    }
};

function detectPitch(samples, sampleRate, noiseFloorRms) {
    if (!samples || samples.length === 0 || calculateRms(samples) < noiseFloorRms) {
        return null;
    }

    const minFrequency = 50;
    const maxFrequency = 1200;
    const minLag = Math.trunc(sampleRate / maxFrequency);
    const maxLag = Math.min(Math.trunc(sampleRate / minFrequency), samples.length >>> 1);

    if (minLag >= maxLag) {
        return null;
    }

    const nsdf = computeNsdf(samples, maxLag);
    const bestLag = findBestPeak(nsdf, minLag, maxLag);
    if (bestLag < 0) {
        return null;
    }

    const interpolatedLag = parabolicInterpolation(nsdf, bestLag);
    if (interpolatedLag <= 0) {
        return null;
    }

    const frequency = sampleRate / interpolatedLag;
    return frequency >= minFrequency && frequency <= maxFrequency ? frequency : null;
}

function computeNsdf(samples, maxLag) {
    const nsdf = new Float64Array(maxLag + 1);

    for (let tau = 0; tau <= maxLag; tau++) {
        let autocorrelation = 0;
        let energy = 0;
        const limit = samples.length - tau;

        for (let i = 0; i < limit; i++) {
            const current = samples[i];
            const delayed = samples[i + tau];
            autocorrelation += current * delayed;
            energy += current * current + delayed * delayed;
        }

        nsdf[tau] = energy > 0 ? (2 * autocorrelation) / energy : 0;
    }

    return nsdf;
}

function findBestPeak(nsdf, minLag, maxLag) {
    const peaks = [];
    let isNegative = true;
    let currentPeakLag = -1;
    let currentPeakValue = -Infinity;

    for (let i = minLag; i <= maxLag; i++) {
        if (nsdf[i] < 0) {
            if (!isNegative && currentPeakLag >= 0) {
                peaks.push([currentPeakLag, currentPeakValue]);
            }
            isNegative = true;
            currentPeakLag = -1;
            currentPeakValue = -Infinity;
        } else {
            isNegative = false;
            if (nsdf[i] > currentPeakValue) {
                currentPeakValue = nsdf[i];
                currentPeakLag = i;
            }
        }
    }

    if (!isNegative && currentPeakLag >= 0) {
        peaks.push([currentPeakLag, currentPeakValue]);
    }

    if (peaks.length === 0) {
        return -1;
    }

    let maxPeakValue = -Infinity;
    for (const [, value] of peaks) {
        maxPeakValue = Math.max(maxPeakValue, value);
    }

    const threshold = maxPeakValue * CLARITY_THRESHOLD;
    const firstAcceptablePeak = peaks.find(([, value]) => value >= threshold);
    return firstAcceptablePeak?.[0] ?? -1;
}

function parabolicInterpolation(data, peakIndex) {
    if (peakIndex <= 0 || peakIndex >= data.length - 1) {
        return peakIndex;
    }

    const alpha = data[peakIndex - 1];
    const beta = data[peakIndex];
    const gamma = data[peakIndex + 1];
    const denominator = 2 * (alpha - 2 * beta + gamma);

    if (Math.abs(denominator) < 1e-10) {
        return peakIndex;
    }

    return peakIndex + (alpha - gamma) / denominator;
}

function calculateRms(samples) {
    let sum = 0;
    for (let i = 0; i < samples.length; i++) {
        sum += samples[i] * samples[i];
    }

    return Math.sqrt(sum / samples.length);
}
