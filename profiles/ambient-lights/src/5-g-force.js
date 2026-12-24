// SC Telemetry - G-force (one effect, its own switch)
// Output contract: return an array of colours, one per LED. '#00000000' is fully transparent.
// An estimate: the game sends the G-force, not the pilot's blackout or redout. The plugin turns it into GStrain.

// Converts a brightness from 0 to 1 into the two hex digits of the alpha channel.
function alphaHex(a) {
  // Keep the value inside the range 0 to 1.
  a = Math.max(0, Math.min(1, a));
  // Scale to 0-255, write as hex, and pad to two digits.
  return ('0' + Math.round(a * 255).toString(16)).slice(-2).toUpperCase();
}

// Warnings come first: step aside while an explosion, a hit or a missile warning plays.
if ($prop('SCTelemetry.Explosion') > 0) return ['#00000000'];
if ($prop('SCTelemetry.derived.hit_annunciator_active') > 0) return ['#00000000'];
if ($prop('SCTelemetry.derived.missile_warning_active') > 0) return ['#00000000'];

// From -1 (redout) to 1 (blackout), 0 in normal flight. It moves slowly, so the light never flashes.
// An older plugin does not send it: read that as 0.
var strain = Number($prop('SCTelemetry.GStrain')) || 0;

// Too much G: the light goes dark, up to 95%.
if (strain > 0) return ['#' + alphaHex(0.95 * strain) + '000000'];
// Too much negative G: a deep red comes up, darker than the hit warning's red.
if (strain < 0) return ['#' + alphaHex(-0.95 * strain) + '8C0A08'];
// Normal flight: transparent, so the ambient light shows.
return ['#00000000'];
