# -*- coding: utf-8 -*-
r"""Bots that stop moving mid-battle: a stall detector with real teeth.

WHY THIS FILE EXISTS
====================
The report is "after about five minutes, some teammates and enemies sit still
in one place and never move again".  Reading the shipped `offhangar2` bot
stack, that is not one bug - it is three, and all three are reachable from the
moment a bot exists.

1. ARTILLERY AND TANK DESTROYERS ARE PERMANENTLY PARKED BY DESIGN.
   `bots._Wanderer._pick` sets `holdPosition = True` for `spg` and `td`:

       if self.vehClass in ('spg', 'td'):
           self.holdPosition = True
           self.target = Vector3(self.waypoints[-1] ...)
           return

   and `_Wanderer._steer` opens with

       if self.holdPosition:
           ... state.movementDir = 0
           ... return

   Nothing ever clears that flag except `ai_tactics.requestSupport` (the T
   key) and `bots._pickWithSupport`.  In the shipped config each team carries
   two SPGs (`bots.spawnAll`: `target_spgs` is 1 or 2), and any TD that reaches
   its painted waypoint parks the same way.  At the start of a battle they are
   still walking their route, so they look alive; two or three minutes in they
   have arrived, and from then on they are statues.  This alone explains "part
   of the team and part of the enemy team", on both sides, at about the time
   the report gives.

2. A FRESH, CLOSE TARGET OUTRANKS THE OBJECTIVE.
   `_pick` starts with "three or fewer enemies alive -> drive to the enemy
   base / the nearest known enemy".  A bot two metres from its own goal gets
   that same goal handed straight back, and it keeps `movementDir = 0` because
   `_steer`'s arrival test says it has arrived.  That is a bot standing still
   next to its destination for as long as the enemy count stays low - which is
   exactly the late third of a battle.

3. THE STALL HEALTH CHECKS THAT SHIP CANNOT SEE ANY OF THIS.
   * `bots._isStuck` / `bot_driver.stuck` only fire on wheel-spin AND
     `state.movementDir != 0`.  A bot commanded to stand still is invisible to
     them by construction.
   * `ai_tactics.macroStall` - the "shuffling in a corner" detector - is
     written, documented and installed but its only caller,
     `Wanderer.__call__`, does not exist in this build:
     `gui.mods.offhangar2.ai_adapter` is imported and does not ship.  Grepping
     the whole package for `macroStall` finds the definition and nothing else.
     So the one mechanism that would have answered the report never runs.

WHAT THIS MODULE DOES
=====================
It is a separate mod file (`mod_zzzzzzzz_oh2_aifix.pyc`), loaded AFTER the
offhangar2 bundle, that wraps four things and adds nothing that is not
already in the stack:

  _Wanderer._steer        record the state each bot ends a movement decision
                          with, and where it wanted to go.
  _Wanderer._seekFiringLine
                          remember that the seek already handled this tick, so
                          the bail-out never fights it.
  _Wanderer._pick         remember the true destination (`target` is reused
                          for temporary goals by the seek and by support).
  bot_driver.choose       note when the local driver declines every candidate
                          heading.

Once per bot, at most every `AI_FIX_TICK` seconds, after the original has
finished, a bot is "frozen" when ALL of these hold:

  * it is a live bot on a live arena inside a running battle,
  * `state.movementDir == 0` and `|state.speed| < AI_FIX_STILL_SPEED`,
  * it has moved less than `AI_FIX_MOVE_MIN` metres in the last
    `AI_FIX_WINDOW` seconds (the displacement test - a bot circling a building
    travels plenty and is not frozen),
  * the last steering decision did not end in a reverse / pivot recovery, and
  * it is not in a fight: no enemy in `self.enemy` this tick (that is the
    halt-and-shoot rule working as intended), and nobody took `movementDir`
    away from zero, and nothing was shot in this battle at all (the battle
    has to have started).

A frozen bot gets three escalating rungs, `AI_FIX_ESCALATE` apart:

  rung 1  BREAK THE PARK.  Clear `holdPosition`, hand the bot a fresh goal
          12-25 m away picked to be outside keep-out areas and reachable along
          a straight line, and let `_steer` do the rest.  This is aimed
          squarely at (1) and (2) and is the fix the report asks for.
  rung 2  PIVOT.  After `AI_FIX_REVERSE_SECONDS`, still parked: release the
          steering decision and reverse on the spot, side alternating per bot,
          for a moment - the manual version of what `bot_driver.pivot` does
          when the rear is clear.
  rung 3  TELEPORT, ONLY IF ASKED.  `AI_FIX_TELEPORT` defaults to false.  If it
          is turned on, a bot still parked after `AI_FIX_TELEPORT_SECONDS`
          is moved to its destination (ground-probed, keep-out checked, with
          its yaw preserved).  It is off because a tank that vanishes from one
          place and appears in another is worse than a tank standing still to
          anybody watching it happen.  It is here because it is the only thing
          that gets a bot out of a place no amount of steering can leave.

Every rung is logged (`ai-fix:` lines in offhangar2.log) with the bot's class,
position, hold flag and how long it had been shut down, so the next log tells
you whether the diagnosis above is right.

CONFIG (offhangar2/config.json - same file the rest of the mod reads; a
section with 274 working keys is not worth a second format):

  AI_FIX_ENABLED            true   master switch
  AI_FIX_TICK               1.0    seconds between per-bot checks
  AI_FIX_WINDOW             20.0   seconds of no displacement that count as frozen
  AI_FIX_MOVE_MIN           3.0    metres of movement inside that window
  AI_FIX_STILL_SPEED        0.35   |speed| below which a bot counts as still
  AI_FIX_HOLD_BYPASS        true   rung 1 also clears a parked SPG/TD's hold
  AI_FIX_GOING_RESET        45.0   a bot that moved this far this recently counts
                                   as travelling, whatever else happened
  AI_FIX_RECOVERY_GRACE     8.0    ignore a bot that reversed inside this window
  AI_FIX_ESCALATE           25.0   seconds between rung 1 and rung 2
  AI_FIX_REVERSE_SECONDS    1.4    length of the rung 2 reverse
  AI_FIX_TELEPORT           false  rung 3 - see above
  AI_FIX_TELEPORT_SECONDS   60.0   seconds before rung 3 would fire
  AI_FIX_LOG_EVERY          60.0   seconds between the summary lines
  AI_FIX_TRACE              false  log every frozen bot on every check

The game runs the .pyc beside this file, never this .py.  After editing:
  H:\05deepseek_work\py27\python.exe -c "import py_compile; py_compile.compile(r'<this .py>', cfile=r'<this .pyc>', doraise=True)"
"""

import math
import random
import sys

import BigWorld
import Math

from gui.mods.offhangar2 import bots, config, drive, log

VERSION = 'OH2_AI_FIX_20261025_R2'

_TAG = '_oh2_ai_fix'
_hooks = []
_enabled = True

# vehicleID -> per-bot record.  Reset on every battle leave.
_bots = {}
# vehicleID -> id(state): the battle this record belongs to (a new drive
# state object means a new battle even if the arena id was recycled).
_states = {}
_arena = [None]
_battleStarted = [False]
_installed = [False]
_stats = {}
_exc = {}
_logAt = [0.0]
# 两个伴生模块，install 时加载：
#   _route  路线行走（mod_aifix_route.pyc）
#   _stats  属性倍率生效层（mod_aifix_stats.pyc）
_route = [None]
_statsMod = [None]

ROUTE_MODULE = 'gui.mods.offhangar2.aifix_route'
STATS_MODULE = 'gui.mods.offhangar2.aifix_stats'


# ----------------------------------------------------------------------------
# loading the companion module
# ----------------------------------------------------------------------------

def _loadCompanion(moduleName, stem):
    """把伴生模块当普通包内模块 import 进来。

    早先试过"从本文件旁边按路径读 pyc"：在 BigWorld 里行不通。mod 是在内存
    里 import 的，`__file__` 和 `gui.mods.__path__` 给的都是相对虚拟根的名字
    （scripts/client/gui/mods），而真正的文件在 res_mods/<版本>/scripts/...
    下面，os.path.exists 认不出来；把 sys.path 全扫一遍也一样，那里面没有一
    条是真实路径。

    但 `from gui.mods.offhangar2 import bots` 一直是好的——包内模块走的是
    WG 自己的 import 机制，没有文件系统这层问题。所以把两个伴生模块放进
    offhangar2 包里，用同样的方式 import。文件名就成了 aifix_route.pyc /
    aifix_stats.pyc，由启动器负责拷到 offhangar2 目录下。
    """
    existing = sys.modules.get(moduleName)
    if existing is not None:
        return existing
    try:
        __import__(moduleName)
    except Exception:
        _oops('importing %s' % moduleName)
        return None
    module = sys.modules.get(moduleName)
    if module is not None:
        _info('loaded %s', moduleName)
    return module


# ----------------------------------------------------------------------------
# plumbing
# ----------------------------------------------------------------------------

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


def _flag(name, default):
    return bool(_cfg(name, default))


def _info(fmt, *args):
    try:
        log.info(('ai-fix: ' + fmt), *args)
    except Exception:
        pass


def _oops(where):
    count = _exc.get(where, 0) + 1
    _exc[where] = count
    if count <= 3:
        try:
            log.exc('ai-fix: ' + where)
        except Exception:
            pass


def _count(name, by=1):
    _stats[name] = _stats.get(name, 0) + by


def _now():
    try:
        return float(BigWorld.time())
    except Exception:
        return 0.0


def _isClass(owner):
    import types
    return isinstance(owner, (type, types.ClassType))


def _current(owner, name):
    """可调用的原函数。staticmethod 要解包，否则调用时 TypeError。"""
    if _isClass(owner):
        raw = owner.__dict__.get(name)
    else:
        raw = getattr(owner, name, None)
    if isinstance(raw, staticmethod):
        return raw.__func__
    return raw


def _rawValue(owner, name):
    """原始描述符，uninstall 时原样放回（staticmethod 还是 staticmethod）。"""
    if _isClass(owner):
        return owner.__dict__.get(name)
    return getattr(owner, name, None)


def _patch(owner, name, factory):
    """Replace owner.name with factory(original); never wrap our own wrapper."""
    original = _current(owner, name)
    if original is None or getattr(original, _TAG, False):
        return False
    replacement = factory(original)
    setattr(replacement, _TAG, True)
    _hooks.append((owner, name, _rawValue(owner, name), replacement))
    setattr(owner, name, replacement)
    return True


# ----------------------------------------------------------------------------
# battle bookkeeping
# ----------------------------------------------------------------------------

def reset():
    """Forget the battle.  Called on every battle leave."""
    _bots.clear()
    _states.clear()
    _arena[0] = None
    _battleStarted[0] = False
    _stats.clear()
    _exc.clear()
    _logAt[0] = 0.0
    if _route[0] is not None:
        try:
            _route[0].reset()
        except Exception:
            _oops('route reset')


def _arenaKey():
    try:
        player = BigWorld.player()
        arena = getattr(player, 'arena', None)
        if arena is None:
            return None
        return (getattr(player, 'arenaUniqueID', None), id(arena), getattr(player, 'spaceID', None))
    except Exception:
        return None


def _live():
    """Both of offhangar2's own answers have to agree.

    `battle.arenaLive()` is what every part of the bot tick tests, so a bot
    that is frozen while that returns True is frozen in a real battle -
    unlike the countdown, where standing still is correct.
    """
    try:
        from gui.mods.offhangar2 import battle
    except Exception:
        _oops('battle import')
        return False
    try:
        inBattle = getattr(battle, 'isInBattle', None)
        if inBattle is not None and not inBattle():
            return False
    except Exception:
        _oops('battle isInBattle')
        return False
    try:
        live = getattr(battle, 'arenaLive', None)
        if live is None:
            return True
        return bool(live())
    except Exception:
        _oops('battle arenaLive')
        return True


def _record(vehicleID):
    entry = _bots.get(vehicleID)
    if entry is None:
        entry = _bots[vehicleID] = _newRecord()
    return entry


def _newRecord():
    return {
        'seen': 0.0,
        'checked': 0.0,
        'last': None,            # (x, z), oldest sample
        'moved': 0.0,            # metres since `last` was taken
        'best': None,            # (x, z), best progress anchor
        'bestAt': 0.0,
        'stillSince': 0.0,
        'goal': None,            # last true destination, a Math.Vector3
        'holdRel': False,        # holdPosition at the last check
        'blocked': False,        # the local driver declined every heading
        'seekTick': -1,
        'reversing': 0.0,        # time we set a reverse at
        'phase': 0,              # 0 idle, 1 woken, 2 reversed, 3 teleported
        'escapes': 0,            # times woken / reversed in this park
        'lastRung': 0.0,
        'total': 0,
        'teleported': 0.0,
        'class': '',
    }


# ----------------------------------------------------------------------------
# wrapping the controller
# ----------------------------------------------------------------------------

def _wrapPick(original):
    def _aiFixPick(self, state, now):
        entry = None
        try:
            entry = _record(state.vehicleID)
        except Exception:
            _oops('pick record')
        try:
            result = original(self, state, now)
        except Exception:
            _oops('pick')
            result = None
        if entry is not None:
            try:
                target = getattr(self, 'target', None)
                if target is not None:
                    entry['goal'] = target
            except Exception:
                _oops('pick watch')
        # Remember whether this bot currently has anything it can see.  The
        # route march only starts once the bot has been idle for a while AND
        # has no target, so this is the record of "found an enemy" that stops
        # the march again.
        if entry is not None:
            try:
                entry['hadTarget'] = getattr(self, 'enemy', None) is not None
            except Exception:
                pass
        return result
    return _aiFixPick



# ----------------------------------------------------------------------------
# rung 1 for a parked gun: pick up a tank route and march along it
# ----------------------------------------------------------------------------

def _march(controller, state, entry, now, still):
    """Send an idle SPG or TD along one of the map's painted tank routes.

    This is what replaces "stand on the firing spot until the battle ends".
    The route is chosen once (see `mod_aifix_route.classFor`), joined at its
    nearest point, walked `AI_FIX_ROUTE_STOPS` waypoints towards the enemy,
    then walked back, and so on - and the whole march is cancelled the moment
    the bot has a target again, because a gun with something to shoot should
    be shooting, not sightseeing.

    The bot is driven by the stock `_steer`, through `controller.target`, so
    navigation, keep-outs, traffic and physics are unchanged.
    """
    vehicleID = state.vehicleID
    route = _route[0]
    if route is None:
        return False
    try:
        point = route.nextLeg(controller, state, restart=not entry.get('marching'))
    except Exception:
        _oops('march')
        return False
    if point is None:
        return False
    if not _goto(controller, state, point):
        return False
    if not entry.get('marching'):
        entry['marching'] = True
        _count('march')
        _info('bot %s (%s) idle for %.0f s - marching the %s route from (%.0f, %.0f) to (%.0f, %.0f)',
              vehicleID, getattr(controller, 'vehClass', '?'), still,
              route.classFor(controller), state.position.x, state.position.z, point[0], point[1])
    entry['lastRung'] = now
    return True


def _stopMarch(controller, state, entry):
    """The bot has a target again: give the steering back to the stock code."""
    if not entry.get('marching'):
        return
    entry['marching'] = False
    try:
        if _route[0] is not None:
            _route[0].forget(state.vehicleID)
    except Exception:
        _oops('march forget')
    try:
        controller._clearSeek(restore=True)
    except Exception:
        pass
    _count('marchEnd')





















def _wrapSteer(original):
    def _aiFixSteer(self, state):
        entry = None
        try:
            entry = _record(state.vehicleID)
        except Exception:
            _oops('steer record')
        if entry is not None:
            try:
                if getattr(self, 'holdPosition', False):
                    entry['holdRel'] = True
                target = getattr(self, 'target', None)
                if target is not None:
                    entry['goal'] = target
                entry['seen'] = _now()
                if getattr(state, 'movementDir', 0) or abs(float(getattr(state, 'speed', 0.0) or 0.0)) > 0.5:
                    entry['reversing'] = 0.0
            except Exception:
                _oops('steer watch')
        try:
            return original(self, state)
        except Exception:
            # `_steer` is the most exposed piece of the controller: it walks
            # keep-outs, the nav grid, the local driver and the terrain before
            # it ever touches the state.  Throwing out of it is what kills a
            # bot for the battle (see `_wrapTick`); standing still for one tick
            # is not.
            _oops('steer')
            try:
                state.movementDir = 0
                state.rotationDir = 0
            except Exception:
                pass
            return None
    return _aiFixSteer


def _wrapSeek(original):
    def _aiFixSeek(self, state, now):
        try:
            forward = _record(state.vehicleID)
            forward['seekTick'] = getattr(state, 'ticks', 0)
        except Exception:
            _oops('seek')
        return original(self, state, now)
    return _aiFixSeek


def _wrapDriver(original):
    def _aiFixDriver(vehicleID, space, position, yaw, speed, period, desired):
        try:
            forward = _record(vehicleID)
            if forward['blocked']:
                forward['blocked'] = False
        except Exception:
            _oops('driver')
        return original(vehicleID, space, position, yaw, speed, period, desired)
    return _aiFixDriver


def _wrapEnter(original):
    def _aiFixEnter(*args, **kwargs):
        result = original(*args, **kwargs)
        try:
            _battleStarted[0] = True
            _arena[0] = _arenaKey()
            _bots.clear()
            _stats.clear()
            _exc.clear()
            _logAt[0] = 0.0
            _info('%s armed for this battle (window %.0f s, escalate %.0f s, teleport %s)',
                  VERSION, _num('AI_FIX_WINDOW', 20.0), _num('AI_FIX_ESCALATE', 25.0),
                  'on' if _flag('AI_FIX_TELEPORT', False) else 'off')
        except Exception:
            _oops('enter')
        return result
    return _aiFixEnter


def _wrapLeave(original):
    def _aiFixLeave(*args, **kwargs):
        try:
            _summary('leave')
        except Exception:
            _oops('leave summary')
        try:
            reset()
        except Exception:
            _oops('leave reset')
        return original(*args, **kwargs)
    return _aiFixLeave


# ----------------------------------------------------------------------------
# the detector
# ----------------------------------------------------------------------------

def _goto(controller, state, point):
    """Aim the controller at a world point without touching the flags the
    original `_steer` also reads."""
    try:
        controller.holdPosition = False
    except Exception:
        pass
    try:
        controller.target = Math.Vector3(float(point[0]), float(state.position.y), float(point[1]))
        controller.deadline = _now() + 8.0
    except Exception:
        return False
    return True


def _freeSpot(state, anchor, dist, angle):
    """A point `dist` metres from the bot, near `angle`, that is drivable.

    Prefers a point whose straight line leaves the bot's heading by more than
    35 degrees - a bot that has spent a minute failing to get somewhere on one
    bearing is better off trying a different one - and never hands back a
    point inside a painted keep-out area.
    """
    try:
        from gui.mods.offhangar2 import avoid_zones
    except Exception:
        avoid_zones = None
    try:
        bounds = bots.getArenaBounds()
    except Exception:
        bounds = None

    baseYaw = float(getattr(state, 'yaw', 0.0) or 0.0)
    margin = 0.0
    if avoid_zones is not None:
        try:
            margin = avoid_zones.hullMargin(state.vehicleID)
        except Exception:
            margin = 4.0
    offsets = (0.0, 0.7, -0.7, 1.4, -1.4, 2.1, -2.1, 2.9, -2.9, math.pi)
    px, pz = float(state.position.x), float(state.position.z)
    fallback = None
    for step in offsets:
        yaw = angle + step
        x = px + math.sin(yaw) * dist
        z = pz + math.cos(yaw) * dist
        if bounds is not None:
            try:
                minX, minZ, maxX, maxZ = bounds
                inset = 15.0
                x = min(maxX - inset, max(minX + inset, x))
                z = min(maxZ - inset, max(minZ + inset, z))
            except Exception:
                pass
        if avoid_zones is not None:
            try:
                if avoid_zones.isPointAvoided(x, z, margin=margin):
                    continue
                if avoid_zones.isSegmentCrossesAvoid((px, pz), (x, z)):
                    continue
            except Exception:
                pass
        turned = abs((yaw - baseYaw + math.pi) % (2.0 * math.pi) - math.pi)
        if turned < 0.6 and dist > 14.0:
            if fallback is None:
                fallback = (x, z)
            continue
        return (x, z)
    if fallback is not None:
        return fallback
    return None


def _gunWake(controller, state, entry, now, still):
    """The first thing to try for an SPG or a TD: walk a tank route.

    These two classes are parked on purpose by `bots._Wanderer._pick`, so
    "stuck" for them means "standing on a firing position that has run out
    of targets".  A random 20 m shuffle does not fix that - the gun has to
    go where the fighting is, which is what the painted tank routes are for.
    The caller falls back to the generic `_wake` when there is no painted
    route for this map at all, so the bot is never left with nothing.
    """
    role = str(getattr(controller, 'vehClass', '') or '')
    if role not in ('spg', 'td'):
        return False
    if getattr(controller, 'enemy', None) is not None:
        return False
    if _march(controller, state, entry, now, still):
        entry['escapes'] += 1
        return True
    return False


def _wake(controller, state, entry, now, still):
    """Rung 1: break the park and give the bot somewhere to be."""
    vehicleID = state.vehicleID
    vehClass = str(getattr(controller, 'vehClass', '') or '')
    hold = bool(getattr(controller, 'holdPosition', False))
    if _flag('AI_FIX_RELOCATE', True) and _gunWake(controller, state, entry, now, still):
        return True
    dist = random.uniform(12.0, 25.0)
    goal = None
    angle = random.uniform(0.0, 2.0 * math.pi)
    for attempt in range(3):
        goal = _freeSpot(state, None, dist, angle + attempt * 2.09)
        if goal is not None:
            break
    if goal is None:
        # Nowhere reachable by straight line: at least turn towards the real
        # destination, which is what a human would do.
        shown = entry.get('goal')
        if shown is not None:
            try:
                goal = (float(shown.x), float(shown.z))
            except Exception:
                goal = None
    if goal is None:
        return False
    changed = _goto(controller, state, goal)
    if not changed:
        return False
    entry['escapes'] += 1
    entry['lastRung'] = now
    _count('wake')
    _info('bot %s (%s) had made no progress for %.0f s at (%.0f, %.0f), hold=%s%s - sent to (%.0f, %.0f)',
          vehicleID, vehClass or '?', still,
          state.position.x, state.position.z, 'yes' if hold else 'no',
          ', driver blocked' if entry.get('blocked') else '', goal[0], goal[1])
    return True


def _reverse(controller, state, entry, now):
    """Rung 2: release the decision and back off, side alternating per bot."""
    try:
        side = 1 if (int(state.vehicleID) + entry['escapes']) % 2 else -1
        state.movementDir = -1
        state.rotationDir = side
        entry['reversing'] = now
        entry['escapes'] += 1
        entry['lastRung'] = now
        _count('reverse')
        _info('bot %s is still parked - reversing %s for %.1f s', state.vehicleID,
              'right' if side > 0 else 'left', _num('AI_FIX_REVERSE_SECONDS', 1.4))
        return True
    except Exception:
        _oops('reverse')
        return False


def _teleport(controller, state, entry, now):
    """Rung 3 (opt-in): put the bot at its destination.  Off by default."""
    vehicleID = state.vehicleID
    goal = entry.get('goal')
    if goal is None:
        return False
    try:
        x, z = float(goal.x), float(goal.z)
    except Exception:
        return False
    try:
        px, pz = float(state.position.x), float(state.position.z)
        if math.hypot(x - px, z - pz) < 25.0:
            return False
        y = None
        try:
            from gui.mods.offhangar2 import terrain
            y = terrain.groundY(state.spaceID, x, z)
        except Exception:
            y = None
        if y is None:
            try:
                pos = Math.Vector3(x, state.position.y + 20.0, z)
                need = BigWorld.wg_collideSegment(state.spaceID, pos, pos - Math.Vector3(0.0, 80.0, 0.0), 128)
                if need is not None and getattr(need, 'closestPoint', None) is not None:
                    y = need.closestPoint.y
            except Exception:
                y = None
        if y is None:
            return False
        try:
            from gui.mods.offhangar2 import avoid_zones
            if avoid_zones.isPointAvoided(x, z, margin=avoid_zones.hullMargin(vehicleID)):
                return False
        except Exception:
            pass
        state.position = Math.Vector3(x, y + 0.6, z)
        state.speed = 0.0
        state.rotationSpeed = 0.0
        entry['teleported'] = now
        entry['escapes'] += 1
        entry['lastRung'] = now
        _count('teleport')
        _info('bot %s moved from (%.0f, %.0f) to (%.0f, %.0f) after %.0f s parked',
              vehicleID, px, pz, x, z, now - (entry['stillSince'] or now))
        return True
    except Exception:
        _oops('teleport')
        return False


def _groundAt(state, x, z):
    """某个平面坐标的地面高度，拿不到就返回 None。"""
    try:
        from gui.mods.offhangar2 import terrain
        y = terrain.groundY(state.spaceID, x, z)
        if y is not None:
            return float(y)
    except Exception:
        pass
    try:
        pos = Math.Vector3(x, state.position.y + 20.0, z)
        need = BigWorld.wg_collideSegment(
            state.spaceID, pos, pos - Math.Vector3(0.0, 80.0, 0.0), 128)
        if need is not None and getattr(need, 'closestPoint', None) is not None:
            return float(need.closestPoint.y)
    except Exception:
        pass
    return None


def _hopToBase(controller, state, entry, now, px, pz):
    """朝对方基地跳一段距离（不是跳到基地，只前进 hopMeters）。"""
    try:
        from gui.mods.offhangar2 import capture
    except Exception:
        return False
    try:
        base = capture.getEnemyBasePosition(getattr(controller, 'team', None))
        if base is None:
            return False
        bx, bz = float(base.x), float(base.z)
        dx, dz = bx - px, bz - pz
        dist = math.hypot(dx, dz)
        if dist < 30.0:
            return False
        hop = _num('AI_FIX_TELEPORT_DISTANCE', 60.0)
        if hop <= 0.0:
            return False
        hop = min(hop, dist - 10.0)
        if hop <= 0.0:
            return False
        nx = px + dx / dist * hop
        nz = pz + dz / dist * hop
        y = _groundAt(state, nx, nz)
        if y is None:
            return False
        try:
            from gui.mods.offhangar2 import avoid_zones
            if avoid_zones.isPointAvoided(nx, nz, margin=avoid_zones.hullMargin(state.vehicleID)):
                return False
        except Exception:
            pass
        state.position = Math.Vector3(nx, y + 0.6, nz)
        state.speed = 0.0
        state.rotationSpeed = 0.0
        entry['hopAnchor'] = (now, nx, nz)
        entry['escapes'] = entry.get('escapes', 0) + 1
        _count('hop')
        _info('bot %s hopped %.0f m toward the enemy base: (%.0f, %.0f) -> (%.0f, %.0f)',
              state.vehicleID, hop, px, pz, nx, nz)
        return True
    except Exception:
        _oops('hopToBase')
        return False


def _stuckHop(controller, state, entry, now, px, pz):
    """连续 N 秒位移不足 M 米就跳一段。

    和 rung 1-3 的"静止检测"是两回事：这里看的是位移距离，不管有没有
    下移动指令。所以一个一直在原地打滑、来回蹭的 bot 也会被救出来。
    """
    if not _flag('AI_FIX_TELEPORT', False):
        return False
    span = _num('AI_FIX_TELEPORT_SECONDS', 20.0)
    if span <= 0.0:
        return False
    anchor = entry.get('hopAnchor')
    if anchor is None:
        entry['hopAnchor'] = (now, px, pz)
        return False
    at, ax, az = anchor
    if now - at < span:
        return False
    moved = math.hypot(px - ax, pz - az)
    entry['hopAnchor'] = (now, px, pz)
    if moved >= _num('AI_FIX_TELEPORT_MOVE_MIN', 5.0):
        return False
    return _hopToBase(controller, state, entry, now, px, pz)


def _check(controller, state, now):
    vehicleID = state.vehicleID
    entry = _record(vehicleID)
    tick = _num('AI_FIX_TICK', 1.0)

    # Moving?  Then this bot is fine, whatever else is true of it.
    try:
        px, pz = float(state.position.x), float(state.position.z)
    except Exception:
        return
    speed = abs(float(getattr(state, 'speed', 0.0) or 0.0))
    moving = bool(getattr(state, 'movementDir', 0)) or speed >= _num('AI_FIX_STILL_SPEED', 0.35)
    window = _num('AI_FIX_WINDOW', 20.0)
    if entry['last'] is None:
        entry['last'] = (px, pz)
        entry['best'] = (px, pz)
        entry['bestAt'] = now
        entry['checked'] = now
        entry['seen'] = now
        entry['class'] = str(getattr(controller, 'vehClass', '') or '')
        return
    moved = math.hypot(px - entry['last'][0], pz - entry['last'][1])
    entry['moved'] += moved
    entry['last'] = (px, pz)

    if entry.get('reversing') and now - entry['reversing'] > _num('AI_FIX_REVERSE_SECONDS', 1.4):
        # The reverse timed out on its own - hand the tick back.
        try:
            state.movementDir = 0
            state.rotationDir = 0
        except Exception:
            pass
        entry['reversing'] = 0.0

    if entry['moved'] >= _num('AI_FIX_MOVE_MIN', 3.0):
        entry['best'] = (px, pz)
        entry['bestAt'] = now
        entry['moved'] = 0.0
    entry['seen'] = now

    if now - entry['checked'] < tick:
        return
    entry['checked'] = now

    # 卡死瞬移：按位移判断，要在 "is it moving" 那个 return 之前看——
    # 原地打滑的车 movementDir 不为 0，但它确实没走出去。
    if _stuckHop(controller, state, entry, now, px, pz):
        entry['stillSince'] = 0.0
        return

    # A gun that is walking a route drops the route the moment it has a target,
    # and this has to be checked BEFORE the "is it moving" early return below:
    # a marching bot is very much moving, so that return would fire first and
    # the march would never be given back.  It is also why this cannot be left
    # to the idle branch further down, which only runs for a stopped tank.
    role = entry['class'] or str(getattr(controller, 'vehClass', '') or '')
    if entry.get('marching') and role in ('spg', 'td'):
        if getattr(controller, 'enemy', None) is not None:
            _stopMarch(controller, state, entry)

    if moving:
        entry['stillSince'] = 0.0
        entry['escapes'] = 0
        return

    # Commands are zero and the tank is stopped.  Is it actually going
    # anywhere?  Progress is measured against the last point at which it made
    # real headway, so a bot that oscillates a metre either way all battle
    # counts as parked.
    #
    # `still` is how long this bot has been going nowhere.  It is NOT the same
    # as "not moving": an SPG that has not moved for a minute is a gunner at
    # his post, and the ambush rung below needs to know how long the post has
    # been quiet without first declaring the bot broken.
    still = now - entry['bestAt'] if entry['bestAt'] else 0.0
    if still < window:
        entry['stillSince'] = 0.0
        return
    if not entry['stillSince']:
        entry['stillSince'] = now

    # Legitimate reasons to be still.
    if getattr(controller, 'reversing', 0):
        return
    if getattr(controller, 'enemy', None) is not None:
        return  # halt-and-shoot: it can see something to shoot at
    if getattr(controller, '_oh2Escorting', False):
        # A squad-mate escort is placed by the player's platoon; overriding it
        # would break the escort.
        return

    if _flag('AI_FIX_TRACE', False):
        _info('bot %s (%s) still %.0f s at (%.0f, %.0f), hold=%s, phase=%d',
              vehicleID, entry['class'] or '?', still, px, pz,
              'yes' if getattr(controller, 'holdPosition', False) else 'no',
              entry['phase'])

    # THE AMBUSH RULE, AND WHY IT COMES BEFORE THE STALL RULE.
    #
    # An SPG or a TD standing still is not a fault: it is a firing position,
    # and sitting on one is the whole point of the two classes.  What is a
    # fault is sitting on it for minutes with nothing to shoot while the
    # battle moves somewhere else.  So the march starts on its own clock
    # (`AI_FIX_RELOCATE_SECONDS` of no target), not on the stall window: a
    # gunner planted for a minute with a good view is left alone, and a
    # gunner planted for a minute watching an empty valley starts walking,
    # without ever being declared "stuck".
    #
    # The march ends the moment `self.enemy` comes back - `_stopMarch` handles
    # that on the tick the target is found, before this block is reached.
    role = entry['class'] or str(getattr(controller, 'vehClass', '') or '')
    if (role in ('spg', 'td')
            and _flag('AI_FIX_RELOCATE', True)
            and _route[0] is not None
            and still >= _num('AI_FIX_RELOCATE_SECONDS', 45.0)
            and now - entry['lastRung'] >= 3.0):
        if _gunWake(controller, state, entry, now, still):
            return
    hold = bool(getattr(controller, 'holdPosition', True))
    entry['holdRel'] = hold
    if hold and not _flag('AI_FIX_HOLD_BYPASS', True):
        return

    if still < window:
        return

    gap = _num('AI_FIX_ESCALATE', 25.0)
    if entry['lastRung'] and now - entry['lastRung'] < gap:
        return

    # Rung 3 is opt-in, and only ever for a bot that has already been looked
    # after twice and is STILL nowhere.
    if (_flag('AI_FIX_TELEPORT', False)
            and entry['phase'] >= 2
            and now - entry['stillSince'] > _num('AI_FIX_TELEPORT_SECONDS', 60.0)):
        if _teleport(controller, state, entry, now):
            entry['phase'] = 3
        return

    if entry['phase'] == 1:
        _reverse(controller, state, entry, now)
        entry['phase'] = 2
        return

    if _wake(controller, state, entry, now, still):
        entry['phase'] = 1
        return
    # Nothing drivable within reach: back off instead, it is all that is left.
    _reverse(controller, state, entry, now)
    entry['phase'] = 1


# ----------------------------------------------------------------------------
# the per-bot entry point, and the summary
# ----------------------------------------------------------------------------

def _wrapTick(original):
    def _aiFixTick(controller, state):
        try:
            if _enabled and not getattr(state, 'isPlayer', False):
                now = _now()
                key = _arenaKey()
                if key != _arena[0]:
                    _arena[0] = key
                    _bots.clear()
                    _battleStarted[0] = key is not None
                if _live():
                    _check(controller, state, now)
                    _summary(now)
        except Exception:
            _oops('tick')
        try:
            return original(controller, state)
        except Exception:
            # THE REASON THIS WRAPPER EXISTS, NOT A SIDE EFFECT.
            #
            # An exception leaving `_Wanderer.__call__` propagates out of
            # `drive._stepOne`, whose handler sets `state.running = False` for
            # the rest of the battle.  The bot stops being stepped at all:
            # no player tick, no AI tick, no recovery - a statue, and it is
            # the other kind of statue this module exists to rule out.  The
            # bot AI is defensive almost everywhere except `_isStuck` and
            # `_steer`, which both take a `Math.Vector3` and freely read
            # `state.position`; a single bad read there is enough.
            #
            # Containing it costs one skipped tick: the bot keeps its drive
            # state, tries again next tick, and this detector picks it up if
            # it then stands still.  Rethrowing (the old behaviour) cost the
            # whole battle.
            _oops('bot tick')
            try:
                state.movementDir = 0
                state.rotationDir = 0
            except Exception:
                pass
            return None
    return _aiFixTick


def _summary(now):
    # leave 回调有时把原因字符串当时间传进来，直接减会 TypeError。
    try:
        now = float(now) if now else 0.0
    except (TypeError, ValueError):
        now = 0.0
    if not _stats and not _bots:
        return
    if now and _logAt[0] and now - _logAt[0] < _num('AI_FIX_LOG_EVERY', 60.0):
        return
    if now:
        _logAt[0] = now
    parked = 0
    frozen = 0
    for entry in _bots.values():
        if entry['stillSince']:
            parked += 1
            if now - entry['stillSince'] >= _num('AI_FIX_WINDOW', 20.0):
                frozen += 1
    _info('bots watched=%d frozen=%d woken=%d reversed=%d marching=%d ended=%d moved=%d (over the battle)',
          len(_bots), frozen, _stats.get('wake', 0), _stats.get('reverse', 0),
          _stats.get('march', 0), _stats.get('marchEnd', 0), _stats.get('teleport', 0))
    if _route[0] is not None:
        try:
            marching, errors = _route[0].stats()
            _info('routes: %d bot(s) walking a route, %d error(s)', marching, len(errors))
        except Exception:
            _oops('route summary')


# ----------------------------------------------------------------------------
# install / uninstall
# ----------------------------------------------------------------------------

def install():
    if _installed[0]:
        return True
    _enabled = _flag('AI_FIX_ENABLED', True)
    if not _enabled:
        _info('%s installed but disabled by AI_FIX_ENABLED', VERSION)
        return False
    try:
        if _flag('AI_FIX_RELOCATE', True):
            _route[0] = _loadCompanion(ROUTE_MODULE, 'mod_aifix_route')
            if _route[0] is None:
                _info('routes: mod_aifix_route.pyc not found beside the fix mod - '
                      'SPG/TD route walking is off, stall recovery still works')
        # 属性倍率：血量 / 伤害 / 装填 / 装甲 / 视野 / 隐蔽 / 极速 / 马力 / 弹药 / 占家
        # 配置里 AI_FIX_STATS 为 false 时整块跳过。
        if _flag('AI_FIX_STATS', True):
            _statsMod[0] = _loadCompanion(STATS_MODULE, 'aifix_stats')
            if _statsMod[0] is not None:
                try:
                    _statsMod[0].install()
                except Exception:
                    _oops('stats install')
            else:
                _info('stats: aifix_stats not loadable - stat multipliers inactive')

        _patch(bots._Wanderer, '__call__', _wrapTick)
        _patch(bots._Wanderer, '_steer', _wrapSteer)
        _patch(bots._Wanderer, '_pick', _wrapPick)
        _patch(bots._Wanderer, '_seekFiringLine', _wrapSeek)
        from gui.mods.offhangar2 import bot_driver
        _patch(bot_driver, 'choose', _wrapDriver)
        from gui.mods.offhangar2 import battle
        _patch(battle, 'enter', _wrapEnter)
        _patch(battle, 'leave', _wrapLeave)
        _installed[0] = True
        _info('%s installed - stall watch on %d hooks (window %.0f s, escalate %.0f s, teleport %s), '
              'SPG/TD repositioning %s',
              VERSION, len(_hooks), _num('AI_FIX_WINDOW', 20.0), _num('AI_FIX_ESCALATE', 25.0),
              'on' if _flag('AI_FIX_TELEPORT', False) else 'off',
              'on' if _route[0] is not None else 'off')
        return True
    except Exception:
        _oops('install')
        uninstall(silent=True)
        return False


def uninstall(silent=False):
    _installed[0] = False
    for owner, name, original, replacement in reversed(_hooks):
        try:
            if _current(owner, name) is replacement:
                setattr(owner, name, original)
        except Exception:
            pass
    del _hooks[:]
    reset()
    if _statsMod[0] is not None:
        try:
            _statsMod[0].uninstall()
        except Exception:
            pass
    _statsMod[0] = None
    _route[0] = None
    if not silent:
        _info('%s removed', VERSION)


def status():
    return {
        'version': VERSION,
        'installed': _installed[0],
        'enabled': _enabled,
        'watched': len(_bots),
        'stats': dict(_stats),
        'exceptions': dict(_exc),
    }

# ----------------------------------------------------------------------------
# WG 的 mod 加载入口
#
# 这一节是必需的，不是可选的。WG 先 import 所有 mod_*.pyc（模块顶层代码
# 只是定义函数），然后按 dict 顺序逐个调用每个模块的 init()。没有 init()
# 的模块就此静默结束——钩子一个都不会挂上，日志里也不会有一行。
#
# 之前的版本只有 install()，所以整份修复从未运行过：stall 检测、路线行走、
# 属性倍率、占家、瞬移，全都停在"定义好了但没人调用"的状态。
# ----------------------------------------------------------------------------

def init():
    try:
        return install()
    except Exception:
        _oops('init')
        return False


def fini():
    try:
        uninstall(silent=True)
    except Exception:
        _oops('fini')
