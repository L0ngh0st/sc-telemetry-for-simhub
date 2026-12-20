// SC Telemetry - explosion (one effect, its own switch)
// Output contract: return an array of colours, one per LED. '#00000000' is fully transparent.
// One white flash, a fireball that burns down to red embers, darkness, then the ambient light returns.

// Runs once from 0 to 1 in four seconds when the pilot dies or the hull reaches zero. 0 the rest of the time.
var t = $prop('SCTelemetry.Explosion') * 4;

// Converts a number from 0 to 255 into two hex digits.
function hex(v) {
  return ('0' + Math.round(Math.max(0, Math.min(255, v))).toString(16)).slice(-2).toUpperCase();
}
// Mixes two colours given as [red, green, blue]. k = 0 gives a, k = 1 gives b.
function mix(a, b, k) {
  // Build the result one channel at a time, fully opaque.
  return '#FF' + [0, 1, 2].map(function (i) { return hex(a[i] + (b[i] - a[i]) * k); }).join('');
}

// No explosion: transparent, so the ambient light shows.
if (!(t > 0)) return ['#00000000'];
// Flash: warm white, once. Never a strobe.
if (t < 0.2) return ['#FFFFF3DC'];
// Fireball: warm white burns down to orange.
if (t < 0.8) return [mix([255, 243, 220], [255, 122, 26], (t - 0.2) / 0.6)];
// Embers: orange cools to a deep red.
if (t < 1.8) return [mix([255, 122, 26], [140, 10, 8], (t - 0.8) / 1.0)];
// The red dies out: the light goes dark.
if (t < 3.0) return [mix([140, 10, 8], [0, 0, 0], (t - 1.8) / 1.2)];
// The dark fades away and the ambient light comes back.
return ['#' + hex(255 * (4 - t)) + '000000'];
