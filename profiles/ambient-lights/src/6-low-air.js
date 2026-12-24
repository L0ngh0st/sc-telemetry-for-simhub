// SC Telemetry - low air (one effect, its own switch)
// Output contract: return an array of colours, one per LED. '#00000000' is fully transparent.
// Out of the ship, in air you cannot breathe, with little oxygen left. The game sends no such warning: the limits are ours.

// Converts a brightness from 0 to 1 into the two hex digits of the alpha channel.
function alphaHex(a) {
  // Keep the value inside the range 0 to 1.
  a = Math.max(0, Math.min(1, a));
  // Scale to 0-255, write as hex, and pad to two digits.
  return ('0' + Math.round(a * 255).toString(16)).slice(-2).toUpperCase();
}

// An explosion has its own effect: step aside while it plays.
if ($prop('SCTelemetry.Explosion') > 0) return ['#00000000'];

// Where you are. Empty without data, and with an older plugin: no alarm then.
var stance = $prop('SCTelemetry.Stance');
// In the seat, the ship gives you air.
if (stance != 'foot' && stance != 'eva') return ['#00000000'];
// Air you can breathe: no alarm, even with an empty tank.
if ($prop('SCTelemetry.actor.environment.breathable_atmosphere') > 0) return ['#00000000'];

// The size of your oxygen supply. 0 means the game does not send it.
var full = Number($prop('SCTelemetry.actor.vitals.oxygen.max')) || 0;
// Unknown oxygen is not low oxygen.
if (full <= 0) return ['#00000000'];
// What is left of it, from 0 to 1.
var left = (Number($prop('SCTelemetry.actor.vitals.oxygen.current')) || 0) / full;
// Half or more left: transparent.
if (left >= 0.5) return ['#00000000'];

// Sine wave from 0 to 1, with a 1-second period.
var alarm = 0.5 + 0.5 * Math.sin(2 * Math.PI * Date.now() / 1000);
// Amber under half, red under a quarter. A 15% floor so the colour never disappears completely.
return ['#' + alphaHex(0.15 + 0.85 * alarm) + (left < 0.25 ? 'E5484D' : 'E3A23B')];
