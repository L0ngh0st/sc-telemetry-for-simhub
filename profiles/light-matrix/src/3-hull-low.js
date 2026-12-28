// SC Telemetry - hull low (one effect, its own switch)
// Output contract: 64 colours, row by row, for a matrix of 8 by 8 lights. All transparent when there is nothing to say.
// A white H for hull, on red: whole, then torn in two.

// CHANGE THIS to suit you: 1 is the normal speed, 0.5 is half as fast, 2 is twice as fast and the most.
var speed = 1;
// CHANGE THESE to suit your lights, from 0 to 1: the white parts, and the parts that are only dimmed.
var white = 0.65, dim = 0.35;

// Without data, or once the ship explodes, there is nothing left to warn about.
if (!($prop('SCTelemetry.Connected') > 0) || $prop('SCTelemetry.Explosion') > 0) return nothing();

// Above 0 while the hull is under the bridge's limit.
if (!($prop('SCTelemetry.derived.hull_low') > 0)) return nothing();

// R is red, W is white.
var whole = ['RRRRRRRR', 'RRWRRWRR', 'RRWRRWRR', 'RRWWWWRR', 'RRWWWWRR', 'RRWRRWRR', 'RRWRRWRR', 'RRRRRRRR'];
var torn = ['RRR..RRR', 'RWR...WR', 'RW...RWR', 'RWW...WR', 'RW...WWR', 'RWR...WR', 'RW...RWR', 'RRR..RRR'];

// Just over a second: whole for a little more than half of it, torn, then whole again.
var t = clock(1.2);
return show(whole, torn, ramp(t, 0.55, 0.65) - ramp(t, 0.9, 1), 1);
