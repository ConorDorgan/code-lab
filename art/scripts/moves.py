"""Renders the dive, belly slide, ledge hang and climb next to real platforms, to check they line up."""
from kit import render, reset
from props import grass_platform
from runner import Pose, belly_slide, build, dive, ledge_climb, ledge_hang

HANG_HEIGHT = 1.3  # RunnerMotor.HangHeight
WALL = 0.36        # distance from the runner's centre to the wall

reset()


def place(obj, x, y, z):
    obj.location = (x, y, z)


place(grass_platform(5, 5), -3.0, 1.2, 0)
place(grass_platform(6, 5), 3.2, -2.5, HANG_HEIGHT - 0.6)
for fn, t, hair, x, y, z in [(dive, 1, "Ponytail", -4.2, -.2, .9), (belly_slide, .2, "Spiky", -2.2, 1.0, 0),
                             (ledge_hang, .2, "Buns", 1.7, WALL, -.6), (ledge_climb, .5, "Afro", 3.4, WALL, .4)]:
    mesh, rig = build(hair)
    fn(Pose(rig), t)
    place(rig, x, y, z)
render("moves.png", (-.2, 0, .5), 13.5, (1600, 800), yaw=118, pitch=16, lens=42)
