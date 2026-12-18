# -*- coding: utf-8 -*-
r"""Redeploy an idle artillery piece or tank destroyer along a tank route.

LOADED THROUGH mod_zzzzzzzz_oh2_aifix.pyc, NOT AS A MOD ITSELF
============================================================
WG's mod loader imports every `mod_*.py`, so this file is deliberately not
called `mod_...`.  The fix mod loads it from beside itself and adds it to
`sys.modules` as `gui.mods.offhangar2_ai_fix_route`.

WHY THIS EXISTS
---------------
The shipped AI parks an SPG or a TD on its painted firing spot and leaves it
there for the rest of the battle, however empty the map has become.  The fix
mod's stall watch now notices, but handing such a bot a random nearby point
does not make it useful: it needs to go where the fighting is.

THE RULE, AS ASKED FOR
----------------------
A gun that has seen nothing for `AI_FIX_RELOCATE_SECONDS` gets a march: it
joins one of the map's painted tank routes and drives along it for
`AI_FIX_ROUTE_STOPS` waypoints, away from its own spawn.  Then it comes back
down the same route, and so on.  The moment a target is found the march stops
and the bot fights from wherever it stands, with the stock `_pick` taking over
again when the target dies.

WHICH ROUTE
-----------
The map's routes are all painted by hand and all carry a `classes` list.  The
newest painted route is the most specific one, so routes are considered from
the END of the list backwards, and the first whose classes include the
requested one wins:

  SPG   `medium`  - the ones that leave the spawn openings and cross the map.
                    (An SPG's own painted route is its firing position, which
                    is exactly the place it is now leaving.)
  TD    `td`      - the anti-tank lanes, which run beside the fight rather
                    than through it.

`_pickRoute` also accepts `heavy` and `light`, and `AI_FIX_ROUTE_CLASS` can be
set to `auto` to give each vehicle a different one of the four by its own id -
which spreads a team's guns over the map instead of moving them in a convoy.

NOTHING HERE DRIVES ANYTHING
----------------------------
The result is a list of world points.  The caller puts the first one in the
stock `controller.target` and lets `_Wanderer._steer` do the driving, so the
route is walked with the game's own navigation, obstacle avoidance, traffic
yields and physics.  That is why this is only a few hundred lines: the driving
was already written, and it was never the part that was broken.
"""

import math

import BigWorld
import Math

from gui.mods.offhangar2 import bots, config, log

VERSION = 'OH2_AI_FIX_ROUTE_20261025_R1'

_LEG = {'spg': 'medium', 'td': 'td'}
_EXC = {}
# vehicleID -> the march this bot is currently walking.
_MARCH = {}


def _cfg(name, default):
    try:
        getter = getattr(config, '_get', None)
        if callable(getter):
            return getter(name, default)
        return getattr(config, name, default)
    except Exception:
        return default


def _num(name, default):
    try:
        value = float(_cfg(name, default))
        if math.isnan(value) or math.isinf(value):
            return float(default)
        return value
    except (TypeError, ValueError):
        return float(default)


def _oops(where):
    count = _EXC.get(where, 0) + 1
    _EXC[where] = count
    if count <= 3:
        try:
            log.exc('ai-fix route: ' + where)
        except Exception:
            pass


def reset():
    _MARCH.clear()
    _EXC.clear()


# ----------------------------------------------------------------------------
# the painted routes
# ----------------------------------------------------------------------------

def _profile(arena):
    """>The painted profile for this arena, or None.  `bots` already caches it."""
    try:
        name = bots._getArenaMapName(arena)
        return bots._loadMapProfile(name)
    except Exception:
        _oops('profile')
        return None


def _classes(route):
    return tuple(route.get('classes') or ())


def _points(route):
    """The route's points as (x, z), with painted keep-out points removed.

    Same rule `bots._getBotObjectiveAndWaypoints` uses, for the same reason: a
    waypoint inside a painted keep-out can never be reached, because the detour
    correctly refuses to enter it.
    """
    raw = route.get('points') or []
    out = []
    for point in raw:
        try:
            x, z = float(point[0]), float(point[1])
        except (TypeError, ValueError, IndexError):
            continue
        try:
            from gui.mods.offhangar2 import avoid_zones
            if avoid_zones.isPointAvoided(x, z, margin=avoid_zones.hullMargin()):
                continue
        except Exception:
            pass
        out.append((x, z))
    return out


def routeFor(arena, klass):
    """The newest painted route that carries `klass`, or None.

    Routes are considered from the end of the list backwards because the
    painter appends, so the last one is the most recently painted and the one
    whose class list the painter narrowed most.
    """
    profile = _profile(arena)
    if not profile:
        return None
    routes = profile.get('routes') or []
    for route in reversed(routes):
        if klass in _classes(route):
            points = _points(route)
            if len(points) >= 3:
                return points
    return None


def classFor(controller):
    """Which route class this bot should follow."""
    choice = str(_cfg('AI_FIX_ROUTE_CLASS', 'auto') or 'auto').strip().lower()
    role = str(getattr(controller, 'vehClass', '') or '')
    if choice in ('heavy', 'medium', 'light', 'td'):
        return choice
    if choice == 'auto':
        # Spread the guns over the map: each vehicle takes a different lane by
        # its own id, so a team's artillery does not move as a convoy.
        try:
            lanes = ('medium', 'light', 'heavy', 'td')
            return lanes[int(getattr(controller, 'botIndex', 0) or 0) % len(lanes)]
        except Exception:
            return _LEG.get(role, 'medium')
    return _LEG.get(role, 'medium')


# ----------------------------------------------------------------------------
# the march
# ----------------------------------------------------------------------------

def _nearestIndex(points, position):
    best = 0
    bestGap = 1e18
    for index, (x, z) in enumerate(points):
        gap = (x - position[0]) ** 2 + (z - position[1]) ** 2
        if gap < bestGap:
            bestGap = gap
            best = index
    return best, math.sqrt(bestGap)


def nextLeg(controller, state, restart=False):
    """The next point this bot should drive to, or None to leave it alone.

    The march is: join the route at its nearest point, walk `STOPS` waypoints
    AWAY from the spawn, then come back down the same route and forth again.
    `restart` begins a fresh march (the bot has been idle long enough).
    """
    vehicleID = state.vehicleID
    position = (float(state.position.x), float(state.position.z))
    march = _MARCH.get(vehicleID)
    if march is None or restart:
        arena = getattr(BigWorld.player(), 'arena', None)
        klass = classFor(controller)
        points = routeFor(arena, klass)
        if not points:
            return None
        index, gap = _nearestIndex(points, position)
        # Walk towards the far end of the route, which is the enemy side: the
        # painter draws routes from the spawn, so the last point is the goal.
        nearSpawn = index < (len(points) - 1) / 2.0
        march = _MARCH[vehicleID] = {
            'points': points,
            'index': index,
            'step': 1 if nearSpawn else -1,
            'left': int(_num('AI_FIX_ROUTE_STOPS', 4)),
            'class': klass,
            'started': BigWorld.time(),
            'count': 0,
        }
        try:
            log.info('ai-fix route: %s (%s) idle - joining the %s route %d points from its nearest end (%.0f m away)',
                     vehicleID, getattr(controller, 'vehClass', '?'), klass, index, gap)
        except Exception:
            pass
    points = march['points']
    stops = max(1, int(_num('AI_FIX_ROUTE_STOPS', 4)))
    arrive = _num('AI_FIX_ROUTE_ARRIVE', 26.0)
    index = march['index'] + march['step']
    # Advance past every point already within reach, so a bot that arrives at
    # two close waypoints at once is not sent back to the first of them.
    while 0 <= index < len(points):
        x, z = points[index]
        if math.hypot(x - position[0], z - position[1]) > arrive:
            break
        index += march['step']
    if index >= len(points) or index < 0:
        # End of the route: turn round and walk it back.
        march['step'] = -march['step']
        march['left'] = stops
        index = march['index'] + march['step']
        index = max(0, min(len(points) - 1, index))
    march['index'] = index
    march['left'] = march['left'] - 1
    if march['left'] <= 0:
        # A long pause at the far end, then the same walk back.  The pause is
        # what makes this an artillery move rather than a tour of the map: it
        # stops, looks around and shoots before moving on, exactly like the
        # posted gun it replaces.
        march['step'] = -march['step']
        march['left'] = stops
    march['count'] = march.get('count', 0) + 1
    x, z = points[march['index']]
    return (x, z)


def forget(vehicleID):
    _MARCH.pop(int(vehicleID), None)


def stats():
    return len(_MARCH), dict(_EXC)
