"""The layout of the kit sheets, shared by the models (folds.py, footballer.py), the artwork (textures.py) and godot/shaders/cloth.gdshader.

One unit of the shirt's sheet is SPAN metres of cloth. The pieces lie on it as a tailor cuts them: the front in the left half, the back in the right half, the sleeves in the
strip below, the collar along the top edge. Heights are those of a player whose neck is NECK metres above the ground, so that badges and numbers sit in the same place on
every body. The shorts have a sheet of their own: four pieces side by side, one unit of which is LEGS metres.
"""
SPAN, NECK = 1.25, 1.532
FLOOR, BASE = .86, .36        # this height of the shirt lies on this line of the sheet
COLLAR = .965                 # the collar lies above this line
SHOULDER = .345               # the sleeves lie below this line
LONG = 1.75                   # a goalkeeper's long sleeve is drawn this much shorter
LEGS, SHORTS, HEM = 1.6, .50, .600   # the heights of the bottom line of the shorts' sheet and of their hem
MIDDLE = .118                 # how far the middle of a leg's piece is from the spine


def torso(x, z, back):
    """Sheet place of a point x metres to the player's right at height z."""
    return (.75 + x / SPAN if back else .25 - x / SPAN), BASE + (z - FLOOR) / SPAN


def leg(x, z, piece):
    """piece: 0 and 1 the front of the left and the right leg, 2 and 3 the back."""
    side = 1 if piece % 2 else -1
    centre = (.375, .125, .625, .875)[piece]
    return centre + (x - side * MIDDLE) / LEGS * (1 if piece > 1 else -1), (z - SHORTS) / LEGS
