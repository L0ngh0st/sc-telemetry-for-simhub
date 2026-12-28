// SC Telemetry - G-force gauge (one effect, its own switch)
// The G curve of the HUD on a row of lights: zero in the middle, G+ to one end, G- to the other. A little G is normal: teal.
// Output contract: return an array of colours, one per LED. '#00000000' is fully transparent.

// CHANGE THIS to your number of lights, the same as LED count beside this script.
var lights = 16;
// Change to true if G+ goes down, or to the left, on your strip.
var flip = false;

// Each half is full at its own limit, in G: a pilot stands less of G-. The plugin's blackout and redout are full at the same two.
var limitUp = 8, limitDown = 4;

// The G-force now. Without data, or out of a ship, it reads 0: the strip stays dark.
var g = Number($prop('SCTelemetry.vehicle.state.flight.instruments.g_meter.current')) || 0;
// Once the frames stop, the last value would stay: read it as 0.
if (!($prop('SCTelemetry.Connected') > 0)) g = 0;

// Converts a brightness from 0 to 1 into the two hex digits of the alpha channel.
function alphaHex(a) {
  // Scale to 0-255, write as hex, and pad to two digits.
  return ('0' + Math.round(a * 255).toString(16)).slice(-2).toUpperCase();
}

// The lights of one half. With an odd number, the middle light stays off.
var half = Math.floor(lights / 2);
// How far that half is lit, from 0 to all its lights.
var lit = Math.min(1, g >= 0 ? g / limitUp : -g / limitDown) * half;

// Start with every light transparent.
var result = [];
for (var i = 0; i < lights; i++) result.push('#00000000');

// Go through the half that is lit, from the middle outwards.
for (var n = 0; n < half; n++) {
  // The light at the tip is dimmed by what is left, so the bar glides and never jumps.
  var level = Math.max(0, Math.min(1, lit - n));
  // Too little to see: leave it transparent.
  if (level < 0.05) break;
  // Each light keeps its colour, by where it starts on the way to the limit: teal, amber from half way, red from
  // three quarters. A strip of 6 lights or fewer is too short for a red one.
  var place = n / half;
  var colour = place < 0.5 ? '2EC4B6' : place < 0.75 ? 'E3A23B' : 'E5484D';
  // G+ runs to the end of the strip, G- to its start.
  var position = g >= 0 ? lights - half + n : half - 1 - n;
  // The strip hangs the other way round: count from the other end.
  if (flip) position = lights - 1 - position;
  // Light it.
  result[position] = '#' + alphaHex(level) + colour;
}
return result;
