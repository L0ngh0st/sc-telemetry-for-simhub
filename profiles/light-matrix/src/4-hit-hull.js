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
var start = ['...RR...', '........', '........', '........', '........', '........', '........', '........'];
var middle = ['..RRRR..', '...RR...', '........', '........', '........', '........', '........', '........'];
var end = ['..rrrr..', '..RRRR..', '...RR...', '........', '........', '........', '........', '........'];

// The tip of the spike comes in, grows, and reaches the ship, holds, then the whole matrix fades out. Three steps, so that the eye can follow the way.
// Never slower than half speed: a hit lasts 1.2 seconds, and its last step must be seen.
var go = h * Math.max(0.5, pace()), seen = 1 - ramp(h, 0.75, 1);
if (go < 0.2) return show(towards(side, start), towards(side, middle), ramp(go, 0.08, 0.15), seen);
return show(towards(side, middle), towards(side, end), ramp(go, 0.24, 0.32), seen);
