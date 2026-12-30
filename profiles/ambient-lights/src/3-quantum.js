// SC Telemetry - quantum drive (one effect, one switch)
// Output contract: return an array of colours, one per LED. '#00000000' is fully transparent.
// Phases, first match wins: spooling up, aligning, travelling, cooling down, idle.

// Converts a brightness from 0 to 1 into the two hex digits of the alpha channel.
function alphaHex(a) {
  // Keep the value inside the range 0 to 1.
  a = Math.max(0, Math.min(1, a));
  // Scale to 0-255, write as hex, and pad to two digits.
  return ('0' + Math.round(a * 255).toString(16)).slice(-2).toUpperCase();
}

// An explosion has its own effect: step aside while it plays.
if ($prop('SCTelemetry.Explosion') > 0) return ['#00000000'];

// Telemetry feed connected: 1 when frames arrive, 0 otherwise.
var live = $prop('SCTelemetry.Connected') > 0;
// Quantum state as text, e.g. QUANTUM_TRAVEL_STATE_ALIGNING.
var qs = '' + $prop('SCTelemetry.vehicle.state.quantum_travel.state');
// Spool ratio from 0 to 1: rises while aligning, and again while cooling down.
var spool = $prop('SCTelemetry.vehicle.state.quantum_travel.spool_ratio');

// Spooling up: the game still says idle. JumpCharge rises from 0 to 1, then falls to 0 once the drive is ready.
if (live && qs.indexOf('IDLE') >= 0) return ['#' + alphaHex($prop('SCTelemetry.JumpCharge')) + '2EC4B6'];
// Aligning: teal fades in with the spool ratio, from transparent at 0 to full teal at 1.
if (live && qs.indexOf('ALIGNING') >= 0) return ['#' + alphaHex(spool) + '2EC4B6'];
// Travelling: teal swells and fades in a slow wave, one full cycle every 4 seconds, never fully off.
if (live && qs.indexOf('TRAVELING') >= 0) {
  // Sine wave from 0 to 1, with a 4-second period.
  var wave = 0.5 + 0.5 * Math.sin(2 * Math.PI * Date.now() / 4000);
  // Keep a 15% floor so the teal never disappears completely.
  return ['#' + alphaHex(0.15 + 0.85 * wave) + '2EC4B6'];
}
// Cooling down: teal fades out as the drive fills again, from full teal at 0 to transparent at 1.
if (live && qs.indexOf('COOLDOWN') >= 0) return ['#' + alphaHex(1 - spool) + '2EC4B6'];
// Off or unknown: transparent, so the ambient light shows.
return ['#00000000'];
