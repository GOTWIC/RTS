"""Station tier 2; the design is in stationkit.py."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import stationkit as K

NAME = "Station_T2"; LEN = 2.05 * K.R[2]; TEX = 4096; AO_DIST = 1.6; ORIGIN = (0, 0, K.BOTTOM_Z); FINE = .16; LODS = ((.35, None, .003), (.12, None, None), (.04, None, None))
EMPTIES = K.empties(2)


def build(k): K.build(k, 2)
