// SC Telemetry - shield down (one effect, its own switch, off at first)
// Output contract: 64 colours, row by row, for a matrix of 8 by 8 lights. All transparent when there is nothing to say.
// A blue shield with its lightning, whole, then torn in two.

// CHANGE THIS to suit you: 1 is the normal speed, 0.5 is half as fast, 2 is twice as fast and the most.
var speed = 1;
// CHANGE THESE to suit your lights, from 0 to 1: the white parts, and the parts that are only dimmed.
var white = 0.65, dim = 0.35;

// Without data, or once the ship explodes, there is nothing left to warn about.
if (!($prop('SCTelemetry.Connected') > 0) || $prop('SCTelemetry.Explosion') > 0) return nothing();

// A ship without shields has none to lose. A shield counts as down under 1%.
if (!($prop('SCTelemetry.derived.has_shields') > 0) || $prop('SCTelemetry.derived.shield_level') > 0.01) return nothing();

// B is blue, A is amber.
var whole = ['BBBBBBBB', 'BBBBAABB', 'BBBAABBB', 'BBAAAABB', 'BBBAABBB', '.BAABBB.', '..BBBB..', '...BB...'];
var torn = ['BBB..BBB', 'BB...AAB', 'BBA..ABB', 'BAA..AAB', 'BBA...BB', 'BAA..BBB', '.B...BB.', '..B..B..'];

// Just over a second: whole for a little more than half of it, torn, then whole again.
var t = clock(1.2);
return show(whole, torn, ramp(t, 0.55, 0.65) - ramp(t, 0.9, 1), 1);
