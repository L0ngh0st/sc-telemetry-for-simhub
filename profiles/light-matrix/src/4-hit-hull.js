// SC Telemetry - hit on the hull (one effect, its own switch)
// Output contract: 64 colours, row by row, for a matrix of 8 by 8 lights. All transparent when there is nothing to say.
// Nothing stops the shot any more: a red spike goes in on the side that was hit, and reaches your ship.

// CHANGE THIS to suit you: 1 is the normal speed, 0.5 is half as fast, 2 is twice as fast and the most.
var speed = 1;
// CHANGE THESE to suit your lights, from 0 to 1: the white parts, and the parts that are only dimmed.
var white = 0.65, dim = 0.35;

// Without data, or once the ship explodes, there is nothing left to warn about.
if (!($prop('SCTelemetry.Connected') > 0) || $prop('SCTelemetry.Explosion') > 0) return nothing();

// Runs once from 0 to 1 in 1.2 seconds at each impact. 0 the rest of the time.
var h = $prop('SCTelemetry.Hit');
// No impact, or one for the other hit effect.
if (!(h > 0) || !($prop('SCTelemetry.HitHull') > 0)) return nothing();
// front, back, left or right. Empty when the ship does not tell.
var side = '' + $prop('SCTelemetry.HitSide');

// Drawn for the front. R is red, a small letter is dimmed. The ship is added in the middle.
var start = ['..RRRR..', '...RR...', '........', '........', '........', '........', '........', '........'];
var end = ['..rrrr..', '..RRRR..', '...RR...', '........', '........', '........', '........', '........'];

// The spike goes in, holds, then the whole matrix fades out.
return show(towards(side, start), towards(side, end), ramp(h * pace(), 0.08, 0.2), 1 - ramp(h, 0.75, 1));
