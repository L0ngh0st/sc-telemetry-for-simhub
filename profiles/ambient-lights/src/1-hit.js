// SC Telemetry - hit warning (one effect, its own switch)
// Output contract: return an array of colours, one per LED. '#00000000' is fully transparent.

// An explosion has its own effect: step aside while it plays.
if ($prop('SCTelemetry.Explosion') > 0) return ['#00000000'];

// Hit warning flag: above 0 while a hit is being taken.
var hit = $prop('SCTelemetry.derived.hit_annunciator_active');

// Hit warning: solid red.
if (hit > 0) return ['#FFE5484D'];
// No hit: transparent, so the ambient light shows.
return ['#00000000'];
