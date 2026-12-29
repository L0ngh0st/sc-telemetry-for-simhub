// SC Telemetry - low air (one effect, its own switch)
// Output contract: 64 colours, row by row, for a matrix of 8 by 8 lights. All transparent when there is nothing to say.
// Out of the ship, in air you cannot breathe: O2 drains in its white tank. The game sends no such warning: the limits are ours.

// CHANGE THIS to suit you: 1 is the normal speed, 0.5 is half as fast, 2 is twice as fast and the most.
var speed = 1;
// CHANGE THESE to suit your lights, from 0 to 1: the white parts, and the parts that are only dimmed.
var white = 0.65, dim = 0.35;

// Without data, or once the ship explodes, there is nothing left to warn about.
if (!($prop('SCTelemetry.Connected') > 0) || $prop('SCTelemetry.Explosion') > 0) return nothing();

// Where you are. In the seat, the ship gives you air.
var stance = $prop('SCTelemetry.Stance');
if (stance != 'foot' && stance != 'eva') return nothing();
// Air you can breathe: no alarm, even with an empty tank.
if ($prop('SCTelemetry.actor.environment.breathable_atmosphere') > 0) return nothing();
// The size of your oxygen supply. 0 means the game does not send it, and unknown oxygen is not low oxygen.
var full = Number($prop('SCTelemetry.actor.vitals.oxygen.max')) || 0;
if (full <= 0) return nothing();
// What is left of it, from 0 to 1. Half or more: nothing to say.
var left = (Number($prop('SCTelemetry.actor.vitals.oxygen.current')) || 0) / full;
if (left >= 0.5) return nothing();

// Draws the tank, with the letters O2 lit from the bottom up to a number of rows, and dimmed above.
function tank(rows) {
  // Amber under half, red under a quarter.
  var colour = left < 0.25 ? 'R' : 'A';
  return ['XXX.XX', 'X.X..X', 'X.X..X', 'X.X.XX', 'X.X.X.', 'X.X.X.', 'XXX.XX'].map(function (row, r) {
    // The two white walls, and between them this row of the letters.
    return 'W' + row.replace(/X/g, r >= 7 - rows ? colour : colour.toLowerCase()) + 'W';
  // The white floor.
  }).concat('WWWWWWWW');
}

// Half the air is 4 rows, a quarter is 2. The last row stays lit to the end.
var level = Math.max(1, left * 8), rows = Math.floor(level);
// More than an eighth left: the next row up fades as the air goes, so the level glides.
if (left >= 0.125) return show(tank(rows), tank(rows + 1), level - rows, 1);
// Almost empty: the whole O2 swells and fades, a little more than once a second. At its lowest it can still be read.
return show(tank(1), tank(7), 0.5 - 0.5 * Math.cos(2 * Math.PI * clock(0.8)), 1);
