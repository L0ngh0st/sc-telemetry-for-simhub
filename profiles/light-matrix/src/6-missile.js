// SC Telemetry - missile warning (one effect, its own switch)
// Output contract: 64 colours, row by row, for a matrix of 8 by 8 lights. All transparent when there is nothing to say.
// The warning of the HUD: arrowheads close in on your ship, the white point. The game does not say where the missile is.

// CHANGE THIS to suit you: 1 is the normal speed, 0.5 is half as fast, 2 is twice as fast and the most.
var speed = 1;
// CHANGE THESE to suit your lights, from 0 to 1: the white parts, and the parts that are only dimmed.
var white = 0.65, dim = 0.35;

// Without data, or once the ship explodes, there is nothing left to warn about.
if (!($prop('SCTelemetry.Connected') > 0) || $prop('SCTelemetry.Explosion') > 0) return nothing();

// Above 0 while a missile warning is active.
if (!($prop('SCTelemetry.derived.missile_warning_active') > 0)) return nothing();

// A is amber, a is amber dimmed: where the arrowheads were. W is white.
var far = ['.A....A.', 'AA....AA', '........', '...WW...', '...WW...', '........', 'AA....AA', '.A....A.'];
var near = ['.aA..Aa.', 'aaA..Aaa', 'AAA..AAA', '...WW...', '...WW...', 'AAA..AAA', 'aaA..Aaa', '.aA..Aa.'];

// A little more than once a second: far, then near for longer, then far again.
var t = clock(0.8);
return show(far, near, ramp(t, 0.25, 0.4) - ramp(t, 0.88, 1), 1);
