#!/bin/bash
# The gun of the power armour (T57). Since round 453 the game model is the textured M5: tools/weapons_textured.sh.
#   tools/armour_gun.sh   (the same as: tools/weapons_textured.sh armour_gun)
exec "$(cd "$(dirname "$0")" && pwd)/weapons_textured.sh" armour_gun "$@"
