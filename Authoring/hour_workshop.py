"""Contact plates of the clockmaker's workshop beside the hour wheel, in the clock tunnel's own coordinates.
The first is the gate in the wheel's rail; the world and the client both take it away for whoever may go in."""
import json
from pathlib import Path

plates = []


def block(x0, x1, y0, y1, z0, z1):
    plates.append([round(v, 5) for v in ((x0+x1)/2, (y0+y1)/2-27, (z0+z1)/2, x1-x0, y1-y0, z1-z0, 0, 0)])


# The gate, exactly as thick and as high as the rail it closes.
block(6.01, 6.09, -.05, 3.55, 54.8, 56.8)
# The passage between the two side gears.
block(6.05, 10.4, -.2, 0, 54.7, 56.9)
block(6.09, 10.4, 0, 2.7, 54.6, 54.8)
block(6.09, 10.4, 0, 2.7, 56.8, 57)
block(6.09, 10.4, 2.65, 2.85, 54.7, 56.9)
# The room.
block(10.4, 16.4, -.2, 0, 52.2, 59.4)
block(10.2, 16.6, 3.2, 3.4, 52, 59.6)
block(10.2, 10.4, 0, 3.2, 52, 54.8)
block(10.2, 10.4, 0, 3.2, 56.8, 59.6)
block(10.2, 10.4, 2.65, 3.2, 54.7, 56.9)
block(16.4, 16.6, 0, 3.2, 52, 59.6)
block(10.2, 16.6, 0, 3.2, 52, 52.2)
block(10.2, 16.6, 0, 3.2, 59.4, 59.6)
# The bench, the tall clock, the cabinet of drawers, the stool.
block(15.55, 16.4, 0, .95, 54.1, 57.5)
block(15.75, 16.4, 0, 2.3, 58.6, 59.4)
block(11.4, 13, 0, 1.25, 58.85, 59.4)
block(14.55, 14.95, 0, .52, 56.9, 57.3)

target = Path(__file__).resolve().parents[1] / 'Server/data/hour_workshop.json'
target.write_text('[\n' + ',\n'.join(map(json.dumps, plates)) + '\n]\n')
