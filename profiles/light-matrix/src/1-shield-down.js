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
// In navigation mode, for quantum travel, the ship switches its shields off itself: nothing to warn about.
if (('' + $prop('SCTelemetry.vehicle.state.master_mode.mode')).indexOf('NAVIGATION') >= 0) return nothing();

// B is blue, A is amber.
var whole = ['BBBBBBBB', 'BBBBAABB', 'BBBAABBB', 'BBAAAABB', 'BBBAABBB', '.BAABBB.', '..BBBB..', '...BB...'];
var cracked = ['BBBB.BBB', 'BBB.AABB', 'BBBA.BBB', 'BBA.AABB', 'BBBA.BBB', '.BA.BBB.', '..B.BB..', '...B....'];
var torn = ['BBB..BBB', 'BB...AAB', 'BBA..ABB', 'BAA..AAB', 'BBA...BB', 'BAA..BBB', '.B...BB.', '..B..B..'];

// Just over a second: whole, then a crack that opens without a stop until it is torn, then it closes softly.
var t = clock(1.2);
if (t < 0.47) return show(whole, cracked, ramp(t, 0.3, 0.47), 1);
if (t < 0.8) return show(cracked, torn, ramp(t, 0.47, 0.64), 1);
return show(torn, whole, ramp(t, 0.8, 1), 1);
