"""Writes Scenarios/WWII-Europe-1939.scene: Europe in September 1939, 120 x 80 squares.

    python tools/make_wwii_europe.py            writes the scene file
    python tools/make_wwii_europe.py --check    only checks, and prints where everything landed

The coastlines are simple polygons written by hand for this game, in degrees; nothing is downloaded and only the
Python standard library is used. ONE function, square(), turns a longitude and latitude into a map square, for the
land and for every city, mine and army alike, so a city cannot end up in the sea because the map was drawn on
another scale. Where a real place falls on a square it cannot have (Helsinki, whose square is mostly gulf), place()
moves it to the nearest square that will do and says so.

Corrections belong HERE, in the tables below (the map's in PATCHES), not in the scene file: a square is 30 km wide and
50 km tall, wider than every strait in Europe, so the straits are cut by hand after the polygons are drawn. The scene
may still be edited by hand, as any scenario may: its last line records what this script wrote, and the script will
not overwrite a file that has been changed since (--force does).

It lives in tools/, not Scenarios/, because everything in Scenarios/ is copied beside the game.
"""
import hashlib
import math
import os
import sys

WEST, NORTH = -11.0, 71.0            # the top left corner
LON_STEP, LAT_STEP = 0.5, 0.45       # degrees in a square: the map runs to 49 E and 35 N
WIDTH, HEIGHT = 120, 80
OUTPUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Scenarios", "WWII-Europe-1939.scene")

SEA, PLAINS, LAND, FOREST, HILLS, MOUNTAIN = "~", ".", ",", "f", "h", "^"


def square(lon, lat):
    """The map square a longitude and latitude fall in. Everything on the map goes through here."""
    return int(math.floor((lon - WEST) / LON_STEP)), int(math.floor((NORTH - lat) / LAT_STEP))


# ───────────────────────── the coastlines, (longitude, latitude) ─────────────────────────

# From the Arctic coast of Russia west round Norway, through the Baltic, down the Atlantic, round the Mediterranean to
# Syria, and back along the map's edge. The Black Sea is cut out of it below.
MAINLAND = [
    (49.6, 68.1), (48.5, 67.7), (47.7, 66.9), (46.0, 66.9), (45.6, 67.7), (46.2, 68.2), (43.4, 68.7), (43.9, 67.2),
    (44.2, 66.4), (43.3, 66.4), (42.2, 66.4), (41.0, 66.7), (40.1, 66.3), (39.9, 65.4), (40.5, 64.6), (39.8, 64.6),
    (38.0, 64.8), (37.0, 65.1), (36.5, 64.9), (37.0, 64.3), (38.0, 64.0), (37.0, 63.8), (35.5, 64.3), (34.7, 64.5),
    (34.8, 65.3), (34.4, 66.2), (33.0, 66.7), (32.5, 67.1), (34.5, 66.7), (36.0, 66.3), (38.5, 66.1), (40.5, 66.4),
    (41.3, 66.8), (40.9, 67.7), (38.5, 68.3), (36.0, 69.1), (33.5, 69.5), (31.0, 69.8), (31.1, 70.4), (29.5, 70.7),
    (28.0, 71.1), (25.8, 71.1), (24.0, 71.0), (22.0, 70.4), (20.0, 70.1), (18.5, 69.8), (16.0, 69.2), (14.5, 68.7),
    (13.2, 68.0), (15.0, 68.2), (14.8, 67.6), (13.8, 66.9), (12.6, 66.1), (12.3, 65.2), (11.0, 64.7), (10.0, 64.1),
    (8.8, 63.6), (7.2, 63.0), (5.7, 62.4), (5.0, 61.8), (4.9, 61.0), (5.0, 60.0), (5.2, 59.2), (5.6, 58.7), (6.6, 58.1),
    (7.6, 58.0), (8.8, 58.5), (9.8, 59.0), (10.4, 59.7), (10.8, 59.2), (11.2, 58.9), (11.3, 58.2), (11.8, 57.6),
    (12.4, 56.9), (12.7, 56.2), (13.0, 55.5), (13.5, 55.3), (14.3, 55.5), (14.4, 56.0), (15.8, 56.1), (16.4, 56.7),
    (16.7, 57.6), (17.0, 58.6), (18.5, 59.2), (19.0, 59.9), (17.6, 60.6), (17.2, 61.1), (17.3, 62.0), (18.3, 62.9),
    (20.0, 63.6), (21.2, 64.5), (21.6, 65.3), (22.4, 65.8), (24.2, 65.8), (25.3, 65.2), (25.2, 64.9), (23.9, 64.3),
    (22.5, 63.6), (21.3, 62.9), (21.4, 61.5), (21.3, 60.9), (22.5, 60.2), (23.2, 60.0), (25.0, 60.2), (27.0, 60.5),
    (28.5, 60.6), (29.9, 60.2), (30.3, 59.95), (29.5, 59.9), (28.3, 59.7), (26.5, 59.6), (24.7, 59.5), (23.5, 59.2),
    (23.6, 58.8), (24.5, 58.4), (24.3, 57.8), (24.2, 57.1), (23.5, 57.0), (22.6, 57.75), (21.5, 57.4), (21.0, 56.6),
    (21.1, 55.7), (21.0, 55.2), (20.0, 54.95), (19.7, 54.4), (18.9, 54.35), (18.4, 54.8), (16.6, 54.55), (14.3, 53.95),
    (13.5, 54.5), (12.4, 54.3), (11.0, 54.0), (10.2, 54.4), (9.9, 54.8), (9.7, 55.4), (10.8, 56.2), (10.3, 56.7),
    (10.5, 57.5), (10.6, 57.75), (9.6, 57.2), (8.3, 57.0), (8.1, 56.2), (8.2, 55.5), (8.8, 54.8), (8.8, 54.1),
    (8.5, 53.7), (7.0, 53.4), (5.5, 53.3), (4.7, 52.9), (4.2, 52.1), (3.5, 51.5), (2.5, 51.1), (1.6, 50.85), (1.5, 50.2),
    (0.2, 49.6), (-1.2, 49.35), (-1.3, 49.7), (-1.9, 49.7), (-1.6, 48.7), (-2.8, 48.7), (-4.7, 48.6), (-4.7, 47.95),
    (-2.7, 47.5), (-2.0, 47.0), (-1.3, 46.2), (-1.2, 45.0), (-1.4, 43.6), (-2.5, 43.35), (-5.0, 43.5), (-7.8, 43.75),
    (-9.2, 43.1), (-8.8, 41.9), (-8.7, 41.0), (-8.9, 40.0), (-9.45, 38.8), (-8.8, 38.3), (-8.9, 37.0), (-7.5, 37.1),
    (-6.4, 36.8), (-6.0, 36.2), (-5.4, 36.1), (-4.4, 36.7), (-2.2, 36.8), (-1.6, 37.4), (-0.7, 37.7), (0.1, 38.7),
    (-0.3, 39.5), (0.6, 40.6), (2.2, 41.4), (3.2, 41.9), (3.1, 43.0), (4.5, 43.4), (6.0, 43.1), (7.5, 43.8), (8.8, 44.4),
    (10.0, 44.0), (10.4, 43.2), (11.2, 42.4), (12.3, 41.7), (13.6, 41.2), (14.4, 40.7), (15.3, 40.0), (15.9, 39.3),
    (16.1, 38.6), (15.7, 37.95), (16.1, 37.95), (16.6, 38.5), (17.1, 39.0), (16.6, 39.7), (17.0, 40.45), (18.3, 39.8),
    (18.5, 40.2), (17.5, 40.85), (16.0, 41.5), (16.1, 41.9), (15.2, 41.95), (14.2, 42.5), (13.5, 43.6), (12.4, 44.2),
    (12.4, 45.2), (13.6, 45.7), (13.6, 45.1), (14.0, 44.9), (14.5, 45.2), (15.2, 44.2), (16.5, 43.5), (18.0, 42.6),
    (19.3, 41.9), (19.4, 41.0), (19.4, 40.4), (20.1, 39.6), (20.8, 38.9), (21.2, 38.3), (21.2, 37.7), (21.7, 36.8),
    (22.5, 36.5), (23.1, 36.5), (23.0, 37.4), (24.0, 37.7), (24.0, 38.2), (23.2, 38.9), (22.9, 39.4), (22.7, 40.2),
    (22.9, 40.5), (23.8, 40.0), (24.3, 40.2), (23.9, 40.7), (26.0, 40.8), (26.2, 40.05), (26.1, 39.5), (26.8, 39.3),
    (26.7, 38.7), (26.4, 38.3), (27.2, 37.7), (27.4, 37.0), (28.3, 36.7), (29.2, 36.3), (30.4, 36.3), (30.7, 36.85),
    (32.0, 36.4), (32.8, 36.05), (34.0, 36.3), (34.9, 36.7), (36.1, 36.7), (35.8, 36.1), (35.8, 35.2), (35.9, 34.5),
    (49.6, 34.5)]

ISLANDS = {
    "Great Britain": [
        (-5.4, 50.1), (-3.6, 50.25), (-2.0, 50.6), (0.3, 50.75), (1.3, 51.1), (0.8, 51.5), (1.7, 52.6), (0.4, 52.95),
        (0.2, 53.4), (-0.2, 54.1), (-1.3, 54.8), (-2.0, 55.8), (-3.0, 56.0), (-2.4, 56.5), (-2.0, 57.2), (-1.9, 57.65),
        (-3.9, 57.65), (-4.0, 57.9), (-3.1, 58.6), (-5.0, 58.6), (-5.7, 57.5), (-6.2, 56.6), (-5.7, 55.5), (-4.8, 55.6),
        (-5.1, 54.8), (-3.5, 54.9), (-3.3, 54.2), (-2.9, 53.6), (-3.1, 53.35), (-4.5, 53.35), (-4.6, 52.8), (-4.1, 52.4),
        (-5.2, 51.9), (-4.3, 51.65), (-3.0, 51.45), (-4.2, 51.15), (-4.9, 50.6)],
    "Ireland": [
        (-10.1, 51.6), (-8.3, 51.7), (-6.4, 52.2), (-6.05, 53.3), (-6.1, 54.0), (-5.6, 54.5), (-6.1, 55.2), (-7.4, 55.3),
        (-8.6, 54.9), (-8.5, 54.3), (-10.0, 54.3), (-9.9, 53.4), (-9.1, 53.2), (-9.9, 52.4)],
    "Hebrides": [(-7.3, 57.1), (-6.3, 58.5), (-6.2, 58.1), (-7.0, 57.0)],
    "Zealand and Funen": [(9.6, 55.5), (10.9, 55.6), (12.5, 56.1), (12.4, 55.3), (12.0, 54.7), (11.0, 55.0), (9.8, 55.0)],
    "Gotland": [(18.0, 57.0), (18.6, 57.9), (19.2, 57.9), (18.6, 57.0)],
    "Saaremaa and Hiiumaa": [(21.9, 58.2), (22.2, 59.0), (23.0, 58.9), (23.3, 58.5), (22.4, 58.1)],
    "Sicily": [(12.4, 38.1), (15.6, 38.25), (15.1, 37.3), (15.1, 36.7), (14.2, 37.0), (12.5, 37.6)],
    "Sardinia": [(8.2, 40.9), (9.2, 41.2), (9.75, 40.6), (9.6, 39.2), (8.5, 38.9), (8.4, 39.8)],
    "Corsica": [(8.6, 42.4), (9.4, 43.0), (9.5, 42.1), (9.2, 41.35), (8.6, 41.8)],
    "Crete": [(23.5, 35.45), (26.3, 35.45), (26.3, 35.0), (23.5, 35.0)],
    "Cyprus": [(32.4, 35.0), (32.9, 35.4), (34.6, 35.7), (34.0, 35.0)],
    "Majorca": [(2.4, 39.6), (3.1, 39.95), (3.5, 39.6), (3.1, 39.3)],
    "North Africa": [
        (-6.8, 34.5), (-6.2, 35.2), (-5.9, 35.9), (-5.3, 35.9), (-4.6, 35.2), (-3.0, 35.4), (-2.1, 35.1), (-1.0, 35.7),
        (0.0, 35.9), (1.3, 36.5), (3.0, 36.8), (5.0, 36.9), (7.8, 36.95), (9.8, 37.3), (11.0, 37.0), (10.6, 36.4),
        (10.6, 35.8), (11.1, 35.2), (10.8, 34.5)],
}

WATER = {
    "Black Sea": [
        (29.0, 41.25), (28.0, 42.0), (27.7, 42.6), (28.0, 43.4), (28.7, 44.2), (29.7, 45.1), (30.7, 46.2), (31.5, 46.6),
        (32.0, 46.2), (33.5, 46.0), (32.6, 45.4), (33.5, 45.1), (33.4, 44.6), (34.2, 44.4), (35.4, 45.0), (36.6, 45.1),
        (37.4, 44.7), (38.5, 44.3), (39.8, 43.5), (41.3, 42.6), (41.6, 41.6), (40.2, 41.0), (38.5, 41.0), (37.0, 41.2),
        (36.0, 41.7), (35.0, 42.0), (33.3, 42.0), (31.4, 41.3)],
    "Sea of Azov": [
        (35.0, 46.2), (35.3, 46.4), (36.8, 46.8), (38.2, 47.1), (39.3, 47.2), (38.3, 46.6), (37.9, 46.0), (37.5, 45.4),
        (36.6, 45.35), (35.4, 45.35), (34.9, 45.8)],
    "Caspian Sea": [
        (49.6, 46.6), (48.5, 46.2), (47.4, 45.6), (46.9, 44.8), (47.4, 43.7), (47.6, 42.9), (48.4, 42.1), (49.2, 41.3),
        (49.6, 41.0)],
    "Lake Ladoga": [(31.0, 60.0), (30.8, 61.0), (31.5, 61.6), (32.9, 60.8), (32.5, 60.1)],
    "Lake Onega": [(34.5, 61.5), (35.0, 62.5), (36.0, 61.9), (36.3, 61.0), (35.5, 60.9)],
    "Lake Vanern": [(12.5, 58.6), (13.0, 59.3), (14.0, 59.0), (13.4, 58.5)],
}

# ───────────────────────── the ground ─────────────────────────

# A range is a line of ridge squares, (longitude, latitude) from end to end, and the hills beside it.
MOUNTAINS = {
    "Alps": [(6.9, 44.5), (6.9, 45.6), (8.0, 46.1), (9.6, 46.5), (11.5, 46.9), (13.0, 47.1), (14.3, 47.4)],
    "Pyrenees": [(-0.9, 42.9), (0.5, 42.7), (1.9, 42.5)],
    "Cantabrian Mountains": [(-6.2, 43.0), (-4.3, 43.1)],
    "Sierra Nevada": [(-3.6, 37.1), (-2.9, 37.1)],
    "Gran Sasso": [(13.2, 42.7), (13.9, 42.0)],
    "Dinaric Alps": [(15.4, 44.9), (16.8, 44.0), (18.3, 43.2), (19.6, 42.6)],
    "Pindus": [(20.8, 40.6), (21.2, 39.6)],
    "Balkan Mountains": [(23.2, 43.1), (25.0, 42.8), (26.2, 42.8)],
    "Rhodope": [(23.5, 41.8), (24.8, 41.7)],
    "Carpathians": [(19.6, 49.3), (20.6, 49.2), (22.8, 48.9), (24.3, 48.3), (25.1, 47.4), (25.7, 46.5), (25.9, 45.7),
                    (24.5, 45.5), (23.0, 45.4)],
    "Scottish Highlands": [(-4.9, 57.4), (-4.4, 56.8)],
    "Scandinavian Mountains": [(7.2, 59.9), (7.8, 61.2), (9.5, 62.2), (12.2, 63.4), (13.6, 64.8), (15.2, 66.2), (16.8, 67.6),
                               (18.8, 68.6), (20.5, 69.2)],
    "Caucasus": [(40.3, 43.7), (42.5, 43.2), (44.5, 42.7), (46.3, 42.2), (47.6, 41.5)],
    "Pontic Mountains": [(38.0, 40.5), (40.0, 40.5), (41.8, 40.8)],
    "Armenian Highland": [(42.5, 39.9), (44.3, 39.8), (45.6, 39.6)],
    "Taurus": [(30.2, 37.3), (32.3, 37.0), (34.6, 37.4), (36.5, 38.0), (39.0, 38.3), (42.0, 38.1)],
    "Zagros": [(44.8, 37.4), (45.6, 36.4), (46.4, 35.3)],
}
HILLS_ONLY = {
    "Apennines": [(8.7, 44.6), (10.5, 44.3), (12.4, 43.5), (13.5, 42.4), (14.8, 41.3), (15.8, 40.4), (16.4, 39.3)],
    "Massif Central": [(2.8, 45.6), (3.5, 44.8), (2.9, 44.4)],
    "Vosges and Jura": [(7.0, 48.1), (6.6, 47.0), (5.9, 46.4)],
    "Black Forest": [(8.2, 48.4), (8.0, 47.8)],
    "Ardennes and Eifel": [(5.4, 50.0), (6.6, 50.3)],
    "Harz and Thuringia": [(10.6, 51.8), (10.8, 50.6)],
    "Ore Mountains and Sudetes": [(12.6, 50.4), (14.0, 50.7), (15.6, 50.8), (16.7, 50.2)],
    "Bohemian Forest": [(12.8, 49.3), (13.8, 48.8)],
    "Pennines": [(-2.0, 53.4), (-2.3, 54.6)],
    "Wales": [(-3.6, 52.9), (-3.5, 51.9)],
    "Scottish Uplands": [(-4.2, 55.3), (-3.0, 55.4)],
    "Sistema Central": [(-6.5, 40.3), (-4.0, 40.9), (-3.0, 41.1)],
    "Iberian System": [(-2.5, 42.0), (-1.2, 40.5)],
    "Sierra Morena": [(-6.0, 38.2), (-3.8, 38.4)],
    "Atlas": [(-5.0, 35.2), (-4.4, 35.0), (1.0, 35.9), (3.5, 36.3), (6.0, 36.3), (8.3, 36.3)],
    "Peloponnese": [(22.1, 37.8), (22.4, 37.0)],
    "Serbia and Macedonia": [(20.6, 43.6), (21.4, 42.4), (21.6, 41.4)],
    "Khibiny": [(33.0, 67.9), (34.5, 67.7)],
    "Valdai": [(33.2, 58.0), (32.8, 56.8)],
    "Central Russian Upland": [(36.4, 53.0), (37.2, 51.8)],
    "Volga Upland": [(45.5, 53.5), (45.6, 51.5)],
    "Donets Ridge": [(38.4, 48.2), (39.2, 48.1)],
    "Crimean Mountains": [(34.3, 44.75), (34.8, 44.85)],
    "Anatolian Plateau": [(30.5, 39.6), (33.8, 40.4), (36.0, 39.6)],
    "Crete": [(24.0, 35.2), (25.0, 35.2)],
    "Corsica": [(9.0, 42.3), (9.1, 41.9)],
    "Sardinia": [(9.3, 40.2), (9.3, 39.8)],
    "Sicily": [(14.6, 37.7), (13.6, 37.8)],
}
# How wooded a region is, 0 to 1: (west, east, south, north, share). The last that covers a square counts.
WOODS = [
    (-11, 49, 35, 71, 0.06), (4, 32, 56, 68.5, 0.55), (28, 49, 57, 66.5, 0.60), (22, 32, 51.3, 57, 0.38),
    (32, 44, 53.5, 57, 0.34), (12, 24, 50.5, 54.5, 0.20), (7.5, 13.5, 47.6, 51.8, 0.24), (4.8, 6.6, 49.6, 50.6, 0.5),
    (-1.4, 0.2, 43.8, 45, 0.5), (22, 27, 45.5, 49, 0.30), (14.5, 21, 42.5, 46, 0.22), (9, 14, 65.5, 71, 0.1),
    (26, 49, 44, 50, 0.03), (38, 45, 41.5, 44, 0.25), (14, 45, 68.5, 71, 0.06)]
# Open farmland and steppe: plains there, elsewhere the mixed "land"
OPEN = [(-1, 4.5, 47, 50.8), (4, 24, 51, 54.5), (16.5, 23, 45.6, 48), (7.5, 12.6, 44.6, 45.8), (25, 49, 44.6, 51.5),
        (24, 28.5, 43.6, 45), (-6, -2, 39, 42.3), (-1, 1.5, 51, 53.2)]

# ───────────────────────── corrections made by eye, after the polygons ─────────────────────────

# (what for, terrain, squares as (x, y) or runs (x1, y1, x2, y2)). Land joins and ships pass diagonally in this game, so a
# strait that must keep armies apart is a chain of sea squares side by side, never corner to corner.
PATCHES = [
    ("The Strait of Dover: a column of sea between Kent and Calais", SEA, [(24, 43, 25, 44), (24, 45), (23, 45)]),
    ("The Strait of Gibraltar: a row of sea between Spain and Morocco", SEA, [(7, 77, 14, 77)]),
    ("The Oresund, open to ships; Copenhagen is on the Danish side", SEA, [(47, 32, 47, 36)]),
    ("The Dardanelles, the Sea of Marmara and the Bosporus", SEA,
     [(73, 69), (73, 68, 75, 68), (75, 67, 80, 67), (80, 64, 80, 66)]),
    ("The Strait of Messina, passable, so Sicily is an island", SEA, [(53, 71, 53, 76)]),
    ("The Strait of Bonifacio between Corsica and Sardinia", SEA, [(37, 66, 43, 66)]),
    ("The Kerch Strait into the Sea of Azov", SEA, [(95, 55, 95, 58)]),
    ("The Gulf of Finland, open as far as Kronstadt", SEA, [(65, 24, 80, 24)]),
    ("The Pentland Firth, so Scapa Flow is an island", SEA, [(13, 26, 18, 27)]),
    ("The North Channel between Ulster and Scotland", SEA, [(11, 33, 11, 38)]),
    ("Orkney (Scapa Flow)", LAND, [(15, 26)]),
    ("Shetland", LAND, [(19, 23)]),
    ("Malta", LAND, [(50, 77)]),
]


# ───────────────────────── drawing ─────────────────────────

def inside(polygon, lon, lat):
    result = False
    for (x1, y1), (x2, y2) in zip(polygon, polygon[1:] + polygon[:1]):
        if (y1 > lat) != (y2 > lat) and lon < (x2 - x1) * (lat - y1) / (y2 - y1) + x1:
            result = not result
    return result


def share(polygon, x, y):
    """How much of a square a polygon covers, from 25 points in it."""
    hits = sum(inside(polygon, WEST + (x + (i + 0.5) / 5) * LON_STEP, NORTH - (y + (j + 0.5) / 5) * LAT_STEP)
               for i in range(5) for j in range(5))
    return hits / 25


def noise(x, y, scale, salt):
    """Smooth pseudo-random 0 to 1, the same on every machine and every run, so woods come in patches, not specks."""
    def at(i, j):
        return hashlib.md5(f"{salt}:{i}:{j}".encode()).digest()[0] / 255
    fx, fy = x / scale, y / scale
    i, j = math.floor(fx), math.floor(fy)
    u, v = fx - i, fy - j
    u, v = u * u * (3 - 2 * u), v * v * (3 - 2 * v)
    return ((at(i, j) * (1 - u) + at(i + 1, j) * u) * (1 - v) + (at(i, j + 1) * (1 - u) + at(i + 1, j + 1) * u) * v)


def line_squares(points):
    squares = []
    for (lon1, lat1), (lon2, lat2) in zip(points, points[1:]):
        steps = max(2, int(max(abs(lon2 - lon1) / LON_STEP, abs(lat2 - lat1) / LAT_STEP) * 4))
        for s in range(steps + 1):
            at = square(lon1 + (lon2 - lon1) * s / steps, lat1 + (lat2 - lat1) * s / steps)
            if at not in squares:
                squares.append(at)
    return squares


def draw():
    grid = [[SEA] * WIDTH for _ in range(HEIGHT)]
    for y in range(HEIGHT):
        for x in range(WIDTH):
            land = max([share(MAINLAND, x, y)] + [share(p, x, y) for p in ISLANDS.values()])
            wet = max(share(p, x, y) for p in WATER.values())
            if land - wet < 0.48:
                continue
            lon, lat = WEST + (x + 0.5) * LON_STEP, NORTH - (y + 0.5) * LAT_STEP
            wooded = [s for w, e, s_, n, s in WOODS if w <= lon <= e and s_ <= lat <= n][-1]
            if 0.65 * noise(x, y, 3.0, "woods") + 0.35 * noise(x, y, 1.3, "trees") < 0.22 + wooded * 0.52:
                grid[y][x] = FOREST
            elif any(w <= lon <= e and s <= lat <= n for w, e, s, n in OPEN):
                grid[y][x] = PLAINS if noise(x, y, 2.0, "open") < 0.7 else LAND
            else:
                grid[y][x] = LAND if noise(x, y, 2.0, "open") < 0.62 else PLAINS

    def put(x, y, terrain):
        if 0 <= x < WIDTH and 0 <= y < HEIGHT and grid[y][x] != SEA:
            grid[y][x] = terrain
    for ridge in MOUNTAINS.values():
        for x, y in line_squares(ridge):
            for dx, dy in ((0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)):
                if noise(x + dx, y + dy, 1.0, "foothills") < 0.75:
                    put(x + dx, y + dy, HILLS)
    for ridge in HILLS_ONLY.values():
        for x, y in line_squares(ridge):
            put(x, y, HILLS)
    for ridge in MOUNTAINS.values():
        # One ridge square in six is a pass: tanks and guns cannot cross a mountain, and no range in Europe is a wall
        for n, (x, y) in enumerate(line_squares(ridge)):
            put(x, y, HILLS if n % 6 == 4 else MOUNTAIN)
    for _, terrain, squares in PATCHES:
        for run in squares:
            x1, y1, x2, y2 = run if len(run) == 4 else run + run
            for y in range(y1, y2 + 1):
                for x in range(x1, x2 + 1):
                    grid[y][x] = terrain
    return grid


# ───────────────────────── who holds what ─────────────────────────

# Every place is (name, longitude, latitude, ...). Coal is not in the game, so the coalfields and ore fields that fed
# Europe's steel are steel here.

FREE_RESOURCES = [
    ("steel", "Kiruna", 20.2, 67.85), ("steel", "Bergslagen", 14.6, 60.2), ("steel", "Bilbao", -3.0, 43.1),
    ("steel", "Bor, Serbia", 22.1, 44.1), ("steel", "Zonguldak", 32.0, 41.0), ("steel", "Kursk", 36.6, 51.7),
    ("steel", "Petsamo nickel", 30.8, 69.3), ("steel", "Ouenza, Algeria", 8.0, 35.9),
    ("oil", "Ploiesti", 26.0, 44.95), ("oil", "Moreni", 25.4, 45.1), ("oil", "Nagykanizsa", 17.0, 46.45),
    ("oil", "Estonian oil shale", 27.2, 59.3), ("oil", "Maikop", 40.1, 44.6), ("oil", "Grozny", 45.7, 43.4),
    ("oil", "Kirkuk", 44.4, 35.5), ("uranium", "Joachimsthal", 12.9, 50.35), ("uranium", "Buhovo", 23.6, 42.75),
    ("uranium", "South Terras, Cornwall", -4.6, 50.4),
]

POWERS = [
    dict(name="Germany", leader="Adolf Hitler", title="Führer", colour="orange", ai="Aggressive",
         stores="gold 60, steel 40, oil 60", upgrades="Roads", upgrades_note="the autobahns",
         note=["Strong, central, and at war on two sides from the first round."],
         cities=[("Berlin", 13.4, 52.5, "capital with Industry"), ("Hamburg", 10.0, 53.55, ""),
                 ("Cologne", 6.95, 50.95, "with Industry"), ("Munich", 11.6, 48.15, ""), ("Vienna", 16.4, 48.2, ""),
                 ("Prague", 14.4, 50.1, ""), ("Breslau", 17.0, 51.1, ""), ("Königsberg", 20.5, 54.7, "")],
         bases=[("Kiel", 10.1, 54.3, "shipyard"), ("Wilhelmshaven", 8.1, 53.5, "shipyard"),
                ("Saarbrücken", 7.0, 49.25, "with Fortify  # the West Wall")],
         mines=[("steel", "Ruhr", 7.3, 51.5), ("steel", "Upper Silesia", 18.2, 50.4), ("steel", "Saxony", 13.2, 51.0),
                ("oil", "Leuna synthetic oil", 12.0, 51.3), ("oil", "Zistersdorf", 16.8, 48.55)],
         units=[("at", (17.2, 53.6), "2 tank, army", "XIX Corps (Guderian) in Pomerania"),
                ("at", (16.2, 53.0), "2 army, artillery", "Fourth Army"),
                ("at", (20.8, 54.0), "2 army, tank", "Third Army in East Prussia"),
                ("at", (16.7, 51.6), "3 army", "Eighth Army"),
                ("at", (18.2, 50.9), "2 tank, army", "Tenth Army, the main blow at Warsaw"),
                ("at", (18.7, 49.7), "army, tank, artillery", "Fourteenth Army, towards Krakow"),
                ("at", (7.6, 49.7), "2 army", "First Army on the Saar"),
                ("at", (7.8, 48.6), "2 army", "Seventh Army on the upper Rhine"),
                ("at", (6.4, 51.6), "2 army", "Army Group C's northern wing"),
                ("in", "Berlin", "2 army, 2 fighter", "the reserve, and Luftflotte 1"),
                ("in", "Breslau", "2 bomber, fighter", "Luftflotte 4 and its Stukas"),
                ("in", "Königsberg", "bomber", ""),
                ("in", "Cologne", "2 army, 2 fighter", "Luftflotte 2"),
                ("in", "Kiel", "battleship, destroyer", "Schleswig-Holstein's squadron in the Baltic"),
                ("in", "Wilhelmshaven", "battleship, 2 submarine", "the pocket battleships and U-boats"),
                ("sea", (-7.5, 58.9), "submarine", "a U-boat already at sea, west of Scotland"),
                ("sea", (12.2, 54.7), "transport", "")]),
    dict(name="Italy", leader="Benito Mussolini", title="Duce", colour="green", ai="Naval",
         stores="gold 40, steel 25, oil 40", upgrades="", upgrades_note="",
         note=["Germany's partner, uneasy with Britain and France. Albania has been Italian since April."],
         cities=[("Rome", 12.5, 41.9, "capital"), ("Milan", 9.2, 45.45, "with Industry"), ("Naples", 14.3, 40.85, ""),
                 ("Venice", 12.3, 45.5, ""), ("Palermo", 13.4, 38.1, ""), ("Tirana", 19.8, 41.3, "")],
         bases=[("Taranto", 17.2, 40.5, "shipyard"), ("La Spezia", 9.8, 44.1, "shipyard"), ("Cagliari", 9.1, 39.2, "")],
         mines=[("steel", "Cogne", 7.6, 45.4), ("steel", "Terni", 12.7, 42.8), ("oil", "Devoll, Albania", 20.1, 40.75)],
         units=[("at", (7.7, 44.9), "3 army", "First and Fourth Armies on the French border"),
                ("at", (13.3, 46.0), "2 army, artillery", "Second Army facing Yugoslavia"),
                ("at", (20.2, 40.3), "2 army, tank", "the troops in Albania"),
                ("in", "Rome", "2 army, tank, fighter", ""),
                ("in", "Milan", "2 fighter, bomber", "the Regia Aeronautica"),
                ("in", "Palermo", "2 army, bomber", ""),
                ("in", "Taranto", "2 battleship, destroyer", "the battle fleet"),
                ("in", "La Spezia", "2 submarine, destroyer", ""),
                ("sea", (18.7, 38.8), "destroyer, submarine", "in the Ionian Sea"),
                ("sea", (18.7, 41.6), "transport", "supplying Albania")]),
    dict(name="United Kingdom", leader="Neville Chamberlain", title="Prime Minister", colour="red", ai="Naval",
         stores="gold 80, steel 30, oil 90", upgrades="", upgrades_note="",
         note=["The strongest fleet, a small army, and bases at both ends of the Mediterranean."],
         cities=[("London", -0.1, 51.5, "capital with Industry, Watchtower  # radar on the coast"),
                 ("Birmingham", -1.9, 52.5, "with Industry"), ("Liverpool", -2.9, 53.45, ""),
                 ("Newcastle", -1.7, 55.0, ""), ("Glasgow", -4.2, 55.9, ""), ("Belfast", -5.95, 54.6, "")],
         bases=[("Scapa Flow", -3.1, 58.9, "shipyard"), ("Portsmouth", -1.1, 50.85, "shipyard"),
                ("Gibraltar", -5.35, 36.15, "shipyard"), ("Malta", 14.45, 35.9, "shipyard with Fortify")],
         mines=[("steel", "Midlands", -1.2, 53.1), ("steel", "South Wales", -3.4, 51.75),
                ("oil", "West Lothian shale oil", -3.5, 55.85)],
         units=[("at", (3.4, 50.4), "2 army, tank", "the British Expeditionary Force, on the Belgian border"),
                ("at", "London", "2 army", ""),
                ("in", "London", "army, tank, 3 fighter", "Fighter Command"),
                ("in", "Birmingham", "2 army, 2 bomber", "Bomber Command"),
                ("in", "Newcastle", "fighter, army", ""),
                ("in", "Glasgow", "army", ""),
                ("in", "Scapa Flow", "2 battleship, destroyer", "the Home Fleet"),
                ("in", "Portsmouth", "2 destroyer, transport", ""),
                ("sea", (-4.2, 59.3), "carrier, destroyer", "HMS Ark Royal, hunting U-boats"),
                ("sea", (2.7, 52.6), "destroyer", "the North Sea convoys"),
                ("in", "Gibraltar", "battleship, destroyer", "Force H's forerunners"),
                ("at", "Malta", "army, artillery", "the island's garrison"),
                ("in", "Malta", "submarine, destroyer, army", "the Mediterranean Fleet")]),
    dict(name="France", leader="Édouard Daladier", title="Premier", colour="blue", ai="Defensive",
         stores="gold 60, steel 30, oil 50", upgrades="", upgrades_note="",
         note=["A large army behind the Maginot Line, a modern fleet, and North Africa."],
         cities=[("Paris", 2.35, 48.85, "capital with Industry"), ("Lille", 3.05, 50.6, ""), ("Lyon", 4.85, 45.75, ""),
                 ("Marseille", 5.4, 43.3, ""), ("Bordeaux", -0.6, 44.85, ""), ("Algiers", 3.05, 36.75, ""),
                 ("Tunis", 10.2, 36.8, "")],
         bases=[("Metz", 6.2, 49.1, "with Fortify  # the Maginot Line"), ("Brest", -4.5, 48.4, "shipyard"),
                ("Toulon", 5.95, 43.15, "shipyard")],
         mines=[("steel", "Lorraine", 5.9, 49.4), ("steel", "Le Creusot", 4.4, 46.8), ("oil", "Pechelbronn", 7.6, 48.95)],
         units=[("at", "Metz", "2 army, artillery", "Third Army in the Maginot forts"),
                ("at", (7.2, 48.4), "2 army, artillery", "Fifth Army in Alsace"),
                ("at", (5.2, 49.6), "2 army, tank", "Second Army before Sedan"),
                ("at", (2.6, 50.4), "2 army, tank", "Seventh Army in Flanders"),
                ("at", (6.4, 45.2), "2 army", "the Army of the Alps"),
                ("in", "Paris", "2 army, tank, 2 fighter", "the general reserve"),
                ("in", "Lyon", "fighter, bomber", "the Armee de l'Air"),
                ("in", "Marseille", "army", ""), ("in", "Algiers", "2 army", ""), ("in", "Tunis", "2 army", ""),
                ("in", "Brest", "battleship, destroyer", "the Force de Raid"),
                ("in", "Toulon", "battleship, destroyer, submarine", "")]),
    dict(name="USSR", leader="Joseph Stalin", title="General Secretary", colour="yellow", ai="Buildup",
         stores="gold 30, steel 30, oil 40", upgrades="", upgrades_note="",
         note=["Vast and slow to move. Bound to Germany by a pact that wears thin (see the feelings below)."],
         cities=[("Moscow", 37.6, 55.75, "capital with Industry"), ("Leningrad", 30.3, 59.95, "with Industry"),
                 ("Kiev", 30.5, 50.45, ""), ("Minsk", 27.55, 53.9, ""), ("Smolensk", 32.0, 54.8, ""),
                 ("Kharkov", 36.25, 50.0, ""), ("Odessa", 30.7, 46.5, ""), ("Rostov", 39.7, 47.2, ""),
                 ("Stalingrad", 44.5, 48.7, ""), ("Gorky", 44.0, 56.3, ""), ("Tbilisi", 44.8, 41.7, ""),
                 ("Baku", 48.9, 40.4, "  # really 49.9 E, just off the map; drawn on its edge")],
         bases=[("Kronstadt", 29.7, 60.0, "shipyard"), ("Sevastopol", 33.5, 44.6, "shipyard")],
         mines=[("steel", "Donbas", 38.0, 48.4), ("steel", "Krivoy Rog", 33.4, 47.9), ("steel", "Tula", 37.6, 54.2),
                ("oil", "Baku oilfield", 48.6, 40.0), ("oil", "Grozny West", 44.6, 43.5)],
         units=[("at", (26.6, 53.6), "2 army, tank", "the Belorussian Front"),
                ("at", (27.8, 54.6), "2 army, artillery", ""),
                ("at", (26.8, 50.3), "2 army, tank", "the Ukrainian Front"),
                ("at", (27.6, 49.4), "2 army, artillery", ""),
                ("at", (29.2, 61.2), "2 army", "the Leningrad district, facing Finland"),
                ("in", "Moscow", "3 army, tank, 2 fighter, bomber", ""),
                ("in", "Leningrad", "2 army, artillery, fighter", ""),
                ("in", "Kiev", "2 army, tank, fighter, bomber", ""),
                ("in", "Tbilisi", "2 army", ""),
                ("in", "Kronstadt", "battleship, submarine", "the Baltic Fleet"),
                ("in", "Sevastopol", "battleship, destroyer, submarine", "the Black Sea Fleet")]),
    dict(name="Poland", leader="Ignacy Mościcki", title="President", colour="pink", ai="Defensive",
         stores="gold 40, steel 20, oil 15", upgrades="", upgrades_note="",
         note=["Attacked from three sides, with allies who are far away. The hardest power to play."],
         cities=[("Warsaw", 21.0, 52.25, "capital with Industry, Fortify"), ("Kraków", 19.95, 50.05, ""),
                 ("Łódź", 19.45, 51.75, ""), ("Poznań", 16.9, 52.4, ""), ("Lwów", 24.0, 49.85, ""), ("Wilno", 25.3, 54.7, "")],
         bases=[("Gdynia", 18.5, 54.5, "shipyard")],
         mines=[("steel", "Katowice", 19.1, 50.5), ("oil", "Boryslaw", 23.4, 49.4)],
         units=[("at", "Warsaw", "2 army, artillery", "the Prusy reserve"),
                ("at", "Poznań", "3 army", "the Poznan Army"),
                ("at", (18.6, 53.3), "2 army", "the Pomorze Army in the Corridor"),
                ("at", (20.6, 53.1), "2 army, artillery", "the Modlin Army"),
                ("at", "Łódź", "2 army, artillery", "the Lodz Army"),
                ("at", "Kraków", "2 army, tank", "the Krakow Army"),
                ("in", "Warsaw", "2 army, tank, 2 fighter", "the Pursuit Brigade"),
                ("in", "Kraków", "army", ""), ("in", "Łódź", "army", ""),
                ("in", "Lwów", "2 army", ""), ("in", "Wilno", "army", ""),
                ("in", "Gdynia", "army, destroyer, submarine", "")]),
]

NEUTRALS = [
    ("Spain", [("Madrid", -3.7, 40.4, "3 army, artillery")]),
    ("Portugal", [("Lisbon", -9.1, 38.7, "2 army")]),
    ("Ireland", [("Dublin", -6.25, 53.35, "2 army")]),
    ("Switzerland", [("Bern", 7.45, 46.95, "3 army, artillery")]),
    ("Sweden", [("Stockholm", 18.05, 59.35, "3 army, artillery")]),
    ("Norway", [("Oslo", 10.75, 59.9, "2 army")]),
    ("Denmark", [("Copenhagen", 12.55, 55.7, "army")]),
    ("Low Countries", [("Amsterdam", 4.9, 52.35, "2 army"), ("Brussels", 4.35, 50.85, "2 army, artillery")]),
    ("Finland", [("Helsinki", 24.95, 60.2, "3 army, artillery")]),
    ("Baltic States", [("Tallinn", 24.75, 59.45, "army"), ("Riga", 24.1, 56.95, "army"), ("Kaunas", 23.9, 54.9, "army")]),
    ("Romania", [("Bucharest", 26.1, 44.45, "3 army, artillery")]),
    ("Hungary", [("Budapest", 19.05, 47.5, "2 army, tank")]),
    ("Yugoslavia", [("Belgrade", 20.45, 44.8, "3 army")]),
    ("Greece", [("Athens", 23.7, 38.0, "3 army")]),
    ("Bulgaria", [("Sofia", 23.3, 42.7, "2 army")]),
    ("Turkey", [("Ankara", 32.85, 39.95, "3 army, artillery")]),
]

FEELINGS = """\
  # Germany invades Poland
  Germany <-> Poland 5

  # Britain and France honour their guarantee, and declare war on the 3rd of September
  United Kingdom -> Germany 20
  France -> Germany 20
  Germany -> United Kingdom 25
  Germany -> France 25
  United Kingdom <-> France 90
  United Kingdom <-> Poland 90
  France <-> Poland 90

  # The Axis. Italy is not yet in the war, so it sits exactly on the line with the three countries Germany is fighting:
  # one point lower is war, and the first blow either way starts it. The game has nothing between war and alliance, so
  # until then Italy also shares sight with them. Both ways, or the one still below 50 would attack the other.
  Germany <-> Italy 80
  Italy <-> United Kingdom 50
  Italy <-> France 50
  Italy <-> Poland 50

  # The pact of the 23rd of August: 5 above the line, and wearing thin. While Poland fights on, the enemy they share
  # draws them together again by 1 every 3 rounds, so a drift slower than that would never break it. As it is, Germany
  # turns on the USSR about 30 rounds in, sooner if Poland is out of the war early. The Soviet side cools more slowly,
  # so that it is Germany that breaks the pact.
  Germany -> USSR 55 drift -1/2
  USSR -> Germany 55 drift -1/3
  USSR <-> Poland 25

  # Wary, not at each other's throats. Kept well above 30: two powers both below 30 towards a third grow friendlier, and
  # Germany and the USSR must not find a second common enemy in the west.
  USSR <-> United Kingdom 40
  USSR <-> France 40

  # The neutral countries a power means to take: below 50, the computer may attack them. Any neutral not named here
  # is left at 50 and nobody attacks it unasked.
  Germany -> Norway 40
  Germany -> Denmark 35
  Germany -> Low Countries 35
  Germany -> Yugoslavia 45
  Germany -> Switzerland 60
  Germany -> Sweden 60
  USSR -> Finland 40
  USSR -> Baltic States 40
  Italy -> Greece 45

  default 40                        # the one pair not listed: Italy with the USSR
"""

DESCRIPTION = [
    "Germany has invaded Poland, and Britain and France have declared war.",
    "Italy waits, and the Soviet Union keeps an uneasy pact with Berlin.",
    "Sixteen neutral countries hope to stay out of it. Play any of the six powers."]


# ───────────────────────── placing it on the map ─────────────────────────

NEIGHBOURS = [(dx, dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1) if dx or dy]


class Board:
    def __init__(self, grid):
        self.grid = grid
        self.taken = {}        # square -> what is there, so nothing is put on top of anything else
        self.moved = []
        self.problems = []
        self.sea = self.region((0, HEIGHT // 2), sea=True)      # every water a ship can reach from the Atlantic
        self.lands = {}

    def terrain(self, at):
        x, y = at
        return self.grid[y][x] if 0 <= x < WIDTH and 0 <= y < HEIGHT else None

    def around(self, at):
        return [(at[0] + dx, at[1] + dy) for dx, dy in NEIGHBOURS if self.terrain((at[0] + dx, at[1] + dy))]

    def region(self, start, sea=False, vehicle=False):
        """Every square that can be reached from one, diagonal steps included, as the game's own pathfinding does."""
        def passable(at):
            t = self.terrain(at)
            return t == SEA if sea else t != SEA and not (vehicle and t == MOUNTAIN)
        seen, queue = {start}, [start]
        while queue:
            for n in self.around(queue.pop()):
                if n not in seen and passable(n):
                    seen.add(n)
                    queue.append(n)
        return seen

    def place(self, name, lon, lat, fits):
        """The square of a real place, or the nearest to it that will do; says so when it had to move."""
        x0, y0 = square(lon, lat)
        candidates = sorted(((x0 + dx, y0 + dy) for dx in range(-3, 4) for dy in range(-3, 4)),
                            key=lambda p: ((p[0] - x0) ** 2 + (1.5 * (p[1] - y0)) ** 2, p))
        for at in candidates:
            if self.terrain(at) and at not in self.taken and fits(at):
                self.taken[at] = name
                gap = max(abs(at[0] - x0), abs(at[1] - y0))
                if gap:
                    self.moved.append(f"{name}: {x0},{y0} -> {at[0]},{at[1]}")
                if gap > 1:
                    self.problems.append(f"{name} had to move {gap} squares, from {x0},{y0} to {at[0]},{at[1]}")
                return at
        self.problems.append(f"{name}: no square near {x0},{y0} will do")
        return x0, y0

    def dry(self, at):
        return self.terrain(at) not in (None, SEA)

    def port(self, at):
        return self.dry(at) and any(n in self.sea for n in self.around(at))


def compose(board):
    """The scene file's lines, everything placed by square()."""
    out = []
    holdings = {}
    # Holdings first, then the deposits, then the units, whatever order the file lists them in: a city has first claim
    # on its square, and an army stands beside it
    for power in POWERS:
        for kind in ("cities", "bases"):
            for name, lon, lat, extra in power[kind]:
                holdings[name] = board.place(name, lon, lat, board.port if extra.startswith("shipyard") else board.dry)
    for _, cities in NEUTRALS:
        for name, lon, lat, _ in cities:
            holdings[name] = board.place(name, lon, lat, board.dry)
    for power in POWERS:
        for _, name, lon, lat in power["mines"]:
            holdings[name] = board.place(name, lon, lat, board.dry)
    for _, name, lon, lat in FREE_RESOURCES:
        holdings[name] = board.place(name, lon, lat, board.dry)

    def line(text, note=""):
        out.append(f"{text:<46} # {note}" if note else text)

    out += [
        "# The European Theater of the Second World War, September 1939.",
        "#",
        "# Made by tools/make_wwii_europe.py from hand-written coastlines, and playable and editable like any scenario",
        "# (docs/Scenario-Format.md has the rules). A lasting correction belongs in that script: it will not overwrite this",
        "# file once it has been edited by hand, unless it is told to with --force, and then the edits here are lost.",
        "#",
        "# The map runs from 11 W to 49 E and from 71 N to 35 N. A square is half a degree of longitude by 0.45 of a degree",
        "# of latitude, so Europe looks a little wide, more so in the north:",
        "#     x = (longitude + 11) / 0.5          y = (71 - latitude) / 0.45          (rounded down)",
        "# Straits narrower than a square are drawn one square wide, so that ships can pass and armies cannot walk across.",
        "# Coal is not in the game: the coalfields and ore fields are steel.",
        "",
        "scenario: The European Theater, September 1939"]
    out += [f"description: {d}" for d in DESCRIPTION]
    out += [f"size: {WIDTH} x {HEIGHT}", "turn-limit: 0                       # no limit: play until only one side is left", "",
            "legend: ~ sea  . plains  , land  f forest  h hills  ^ mountains", "",
            "# The number after each row is its y; the ruler gives x.",
            "#  " + "".join(f"{x:<10}" for x in range(0, WIDTH, 10)), "map:"]
    out += ["  " + "".join(row) + f"  # {y}" for y, row in enumerate(board.grid)]

    out += ["", "# Deposits nobody is digging yet, most of them in neutral countries: anyone with a Miner may."]
    for kind, name, _, _ in FREE_RESOURCES:
        x, y = holdings[name]
        out.append(f"resource {kind} {x},{y} {name}")

    for power in POWERS:
        out += [""] + [f"# {note}" for note in power["note"]] + [f"power {power['name']}"]
        out += [f"  leader: {power['leader']}", f"  title: {power['title']}", f"  colour: {power['colour']}",
                f"  ai: {power['ai']}", f"  stores: {power['stores']}"]
        if power["upgrades"]:
            line(f"  upgrades: {power['upgrades']}", power["upgrades_note"])
        for kind, word in (("cities", "city"), ("bases", "base")):
            for name, _, _, extra in power[kind]:
                x, y = holdings[name]
                flags, _, note = extra.partition("#")
                line(f"  {word} {name} {x},{y} {flags.strip()}".rstrip(), note.strip())
        for kind, name, _, _ in power["mines"]:
            x, y = holdings[name]
            out.append(f"  mine {kind} {x},{y} {name}")
        for where, spot, units, note in power["units"]:
            if isinstance(spot, str):
                line(f"  units {where} {spot}: {units}", note)
                continue
            vehicles = any(v in units for v in ("tank", "artillery", "anti-aircraft"))
            total = sum(int(part.split()[0]) if part.split()[0].isdigit() else 1 for part in units.split(", "))
            if total > 3:
                board.problems.append(f"{power['name']}: \"{units}\" is more than a square's 3")
            what = f"{power['name']}'s {note or units}"
            if where == "sea":
                x, y = board.place(what, *spot, lambda at: at in board.sea)
            else:
                x, y = board.place(what, *spot, lambda at: board.dry(at) and not (vehicles and board.terrain(at) == MOUNTAIN))
            line(f"  units at {x},{y}: {units}", note)

    out += ["", "# The neutral countries: grey, they defend their cities, never attack, and can be taken."]
    for name, cities in NEUTRALS:
        out.append(f"neutral {name}")
        for city, _, _, garrison in cities:
            x, y = holdings[city]
            out.append(f"  city {city} {x},{y} garrison {garrison}")

    out += ["", "# From 50 up a power is on the other's side and will not attack it; below 50 it is hostile, the more so nearer 0.",
            "feelings:"]
    out += FEELINGS.rstrip("\n").split("\n")
    return out, holdings


def check(board, holdings):
    """What must be true of the map, or the war cannot be fought on it."""
    land = {name: board.region(at) for name, at in holdings.items() if name in
            ("Berlin", "London", "Dublin", "Palermo", "Cagliari", "Algiers", "Malta", "Scapa Flow", "Ankara", "Gibraltar")}

    def together(a, b, yes=True):
        if (holdings[b] in land[a]) != yes:
            board.problems.append(f"{a} and {b} should {'' if yes else 'not '}be joined by land")
    for city in ("Paris", "Warsaw", "Moscow", "Madrid", "Rome", "Athens", "Stockholm", "Oslo", "Copenhagen", "Ankara", "Gibraltar"):
        together("Berlin", city)
    for city in ("London", "Dublin", "Palermo", "Cagliari", "Algiers", "Malta", "Scapa Flow"):
        together("Berlin", city, False)
    together("London", "Dublin", False)
    together("London", "Scapa Flow", False)
    together("London", "Glasgow")
    # A strait that ships can pass and an army cannot: Turkey is reached by way of the Caucasus, not over the Bosporus
    west = board.region(holdings["Berlin"]) - {at for at in board.region(holdings["Berlin"]) if at[0] > 100}
    seen, queue = {holdings["Berlin"]}, [holdings["Berlin"]]
    while queue:
        for n in board.around(queue.pop()):
            if n in west and n not in seen:
                seen.add(n)
                queue.append(n)
    if holdings["Ankara"] in seen:
        board.problems.append("the Turkish straits can be crossed on foot")
    tanks = board.region(holdings["Berlin"], vehicle=True)
    for city in ("Paris", "Warsaw", "Moscow", "Madrid", "Rome", "Athens", "Tbilisi", "Ankara"):
        if holdings[city] not in tanks:
            board.problems.append(f"tanks cannot drive from Berlin to {city}: a mountain range has no pass")


def main():
    board = Board(draw())
    lines, holdings = compose(board)
    check(board, holdings)
    for note in board.moved:
        print("moved to a square that will do:", note)
    for problem in board.problems:
        print("PROBLEM:", problem)
    if board.problems:
        return 1
    if "--check" in sys.argv:
        return 0
    body = "\r\n".join(lines) + "\r\n"

    def stamp(text):
        return "# written by tools/make_wwii_europe.py " + hashlib.sha256(text.replace("\r\n", "\n").encode("utf-8")).hexdigest()[:16]
    if os.path.exists(OUTPUT) and "--force" not in sys.argv:
        with open(OUTPUT, encoding="utf-8-sig", newline="") as f:
            old, _, tail = f.read().replace("\r\n", "\n").rpartition("# written by ")
        if stamp(old) != "# written by " + tail.strip():
            print("The scene file has been edited by hand since this script wrote it. Move the edits into this script, or run it with "
                  "--force to lose them.")
            return 1
    with open(OUTPUT, "w", encoding="utf-8", newline="") as f:
        f.write(body + stamp(body) + "\r\n")
    print("wrote", os.path.normpath(OUTPUT))
    return 0


if __name__ == "__main__":
    sys.exit(main())
