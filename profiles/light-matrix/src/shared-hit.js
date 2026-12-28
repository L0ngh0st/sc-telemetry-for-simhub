
// Turns a drawing made for the front towards the side that was hit. No side told: it comes from all four.
function towards(side, drawing) {
  // The light to copy, for each side. A drawing is read as drawing[row][column].
  var from = {
    front: function (r, c) { return drawing[r][c]; },
    back: function (r, c) { return drawing[7 - r][c]; },
    left: function (r, c) { return drawing[c][r]; },
    right: function (r, c) { return drawing[7 - c][r]; }
  };
  // One side, or all of them.
  var sides = from[side] ? [side] : ['front', 'back', 'left', 'right'], rows = [];
  for (var r = 0; r < 8; r++) {
    var row = '';
    for (var c = 0; c < 8; c++) {
      // The four lights in the middle are your ship.
      var letter = (r == 3 || r == 4) && (c == 3 || c == 4) ? 'W' : '.';
      // Around it, a full colour wins over a dimmed one, and a dimmed one over an unlit light.
      if (letter == '.') sides.forEach(function (s) {
        var other = from[s](r, c);
        if (other != '.' && (letter == '.' || other == other.toUpperCase())) letter = other;
      });
      row += letter;
    }
    rows.push(row);
  }
  return rows;
}
