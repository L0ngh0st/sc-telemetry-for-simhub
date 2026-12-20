// SC Telemetry - missile warning (one effect, its own switch)
// Output contract: return an array of colours, one per LED. '#00000000' is fully transparent.

// Converts a brightness from 0 to 1 into the two hex digits of the alpha channel.
function alphaHex(a) {
  // Keep the value inside the range 0 to 1.
  a = Math.max(0, Math.min(1, a));
  // Scale to 0-255, write as hex, and pad to two digits.
  return ('0' + Math.round(a * 255).toString(16)).slice(-2).toUpperCase();
}

// An explosion has its own effect: step aside while it plays.
if ($prop('SCTelemetry.Explosion') > 0) return ['#00000000'];

// Missile warning flag: above 0 while a missile lock warning is active.
var missile = $prop('SCTelemetry.derived.missile_warning_active');

// Missile warning: amber wave, one full cycle every second.
if (missile > 0) {
  // Sine wave from 0 to 1, with a 1-second period.
  var alarm = 0.5 + 0.5 * Math.sin(2 * Math.PI * Date.now() / 1000);
  // Keep a 15% floor so the amber never disappears completely.
  return ['#' + alphaHex(0.15 + 0.85 * alarm) + 'E3A23B'];
}
// No missile warning: transparent.
return ['#00000000'];
