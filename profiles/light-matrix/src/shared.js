
// ---- The drawing tools. The same in every effect of this file; nothing to change below. ----

// 64 transparent lights: the effect under this one shows, or the matrix stays dark.
function nothing() {
  return new Array(64).fill('#00000000');
}
// One letter of a drawing as [red, green, blue]. A small letter is the same colour, dimmed.
function paint(letter) {
  // White, amber, red, blue. Anything else is a light that is off.
  var full = { W: [213, 220, 224], A: [227, 162, 59], R: [229, 72, 77], B: [47, 107, 255] }[letter.toUpperCase()] || [0, 0, 0];
  // White lights all three colours at once, so it is held back: the alarm colour must stay the strongest.
  var level = letter == 'W' ? white : letter == letter.toLowerCase() ? dim : 1;
  // Apply that brightness to the three channels.
  return full.map(function (v) { return v * level; });
}
// Converts a number from 0 to 255 into two hex digits.
function hex(v) {
  return ('0' + Math.round(Math.max(0, Math.min(255, v))).toString(16)).slice(-2).toUpperCase();
}
// Shows a drawing on its way to another one: k = 0 is the first, k = 1 the second. seen fades the whole matrix, from 0 to 1.
function show(first, second, k, seen) {
  // Put the 8 rows of each drawing end to end.
  var a = first.join(''), b = second.join(''), result = [];
  for (var i = 0; i < 64; i++) {
    // The two colours of this light.
    var from = paint(a[i]), to = paint(b[i]);
    // Mix them. The lights that are off are black, not transparent: a warning hides the less urgent one under it.
    result.push('#' + hex(255 * seen) + from.map(function (v, c) { return hex(v + (to[c] - v) * k); }).join(''));
  }
  return result;
}
// The speed chosen at the top, kept between a quarter and twice: faster would be a flashing light, which can harm some people.
function pace() {
  return Math.max(0.25, Math.min(2, Number(speed) || 1));
}
// Where we are in a movement that starts again every so many seconds, from 0 to 1.
function clock(seconds) {
  return Date.now() / 1000 * pace() % seconds / seconds;
}
// Goes from 0 to 1, softly, between two moments. Nothing here ever jumps from on to off.
function ramp(now, start, end) {
  // How far between the two, kept inside 0 to 1.
  var x = Math.max(0, Math.min(1, (now - start) / (end - start)));
  // Slow at both ends.
  return x * x * (3 - 2 * x);
}
