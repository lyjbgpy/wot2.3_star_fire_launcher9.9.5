# -*- coding: utf-8 -*-
r"""让启动器里配的属性倍率真正生效。

LOADED THROUGH mod_zzzzzzzz_oh2_aifix.pyc，不是独立的 mod 文件。

为什么这样拆分
--------------
启动器只写 config.json，不生成代码。真正把配置变成游戏行为的，
是这个模块。它由修复模块在 install 时加载并调用 install()。

覆盖范围（第一版）
------------------
  AI_FIX_PLAYER_HP_MULT             玩家血量倍率
  AI_FIX_PLAYER_DAMAGE_MULT         玩家伤害倍率
  AI_FIX_PLAYER_RELOAD_MULT         玩家装填时间倍率（1.0 = 原版）
  AI_FIX_PLAYER_ARMOR_MULT          玩家装甲倍率
  AI_FIX_BOT_<类别>_HP_PCT          bot 血量百分比
  AI_FIX_BOT_<类别>_DAMAGE_PCT      bot 伤害百分比
  AI_FIX_BOT_<类别>_RELOAD_PCT      bot 装填时间百分比（33 = 快 3 倍）
  AI_FIX_BOT_<类别>_ARMOR_PCT       bot 装甲百分比

还没接上的（下一版）
--------------------
  弹药数量、极速、马力、视野、隐蔽、占家速度。
  它们的注入点更难（弹夹在 loadout 时就分配好、视野/隐蔽在 spotting 的
  发现公式里、占家速率写死在 capture._tick 的循环里），需要单独处理。

设计原则
--------
* 只包装，不改原文件。
* 任何一项读不到配置就按原版（1.0 / 100%）处理，绝不因为配置缺失而改变行为。
* 每个包装都自己 try/except，出错就退回原版行为。
"""

import BigWorld

from gui.mods.offhangar2 import bots, config, log

VERSION = 'OH2_AI_FIX_STATS_20261026_R1'

_TAG = '_oh2_stats'
_hooks = []
_EXC = {}
_installed = [False]

# 类别 -> config 里的前缀
_CLASS_PREFIX = {
    'light': 'LIGHT',
    'medium': 'MEDIUM',
    'heavy': 'HEAVY',
    'td': 'TD',
    'spg': 'SPG',
}

DEFAULT_MULT = 1.0


# ----------------------------------------------------------------------------
# 小工具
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
        if value != value or value in (float('inf'), float('-inf')):
            return float(default)
        return value
    except (TypeError, ValueError):
        return float(default)


def _info(fmt, *args):
    try:
        log.info('ai-fix stats: ' + fmt, *args)
    except Exception:
        pass


def _awardPerBattle():
    """每局结束按配置给债券 / 金币。

    在 battle.leave 之后调用。配置是 0 就什么都不做，避免无谓写盘。
    """
    try:
        bonds = int(_num('AI_FIX_BONDS_PER_BATTLE', 0))
        gold = int(_num('AI_FIX_GOLD_PER_BATTLE', 0))
        if bonds <= 0 and gold <= 0:
            return False

        from gui.mods.offhangar2 import account_data
        acc = account_data.getAccount()

        awarded = []
        if bonds > 0:
            try:
                # 债券 = crystal
                acc.crystal = int(getattr(acc, 'crystal', 0) or 0) + bonds
                awarded.append('bonds+%d' % bonds)
            except Exception:
                _oops('award bonds')
        if gold > 0:
            try:
                acc.gold = int(getattr(acc, 'gold', 0) or 0) + gold
                awarded.append('gold+%d' % gold)
            except Exception:
                _oops('award gold')

        if awarded:
            try:
                acc.save()
            except Exception:
                _oops('save award')
            _info('per-battle reward: %s', ', '.join(awarded))
            # 顺手刷新导出文件，启动器那边立刻能看到新数值
            try:
                exportPlayerData()
            except Exception:
                pass
        return True
    except Exception:
        _oops('awardPerBattle')
        return False


# ---------------------------------------------------------------------------
# 火炮远程可见性：取消 565 米渲染裁剪
#
# OH2 的 spotting._applyToWorld() 在决定画不画之前多做了一次距离裁剪，
# renderRange 取自 config.SPOTTING_MAX_RENDER（默认 565 米，不走 _get，
# 所以外部改配置改不动）。火炮停在 500~800 米外时整张图大半在裁剪范围外，
# 被队友点亮的目标也不画，只留一层贴地阴影。
#
# 置 0 表示"不做距离裁剪"，已点亮的目标全距离渲染。
# ---------------------------------------------------------------------------
_SPOTTING_NAMES = ('SPOTTING_MAX_RENDER',)
_spottingApplied = [False]
_origRender = [None]

# 视野外显示被点亮的目标：火炮默认开（这是原来就有的修复），
# 其他车型要手动打开——否则轻坦中坦在视野外也能看到人，等于作弊。
_SIGHT_BYPASS = {
    'light': 'AI_FIX_SIGHT_LIGHT',
    'medium': 'AI_FIX_SIGHT_MEDIUM',
    'heavy': 'AI_FIX_SIGHT_HEAVY',
    'td': 'AI_FIX_SIGHT_TD',
}


def _sightBypassOn(cls):
    key = _SIGHT_BYPASS.get(cls)
    if not key:
        return False
    try:
        return bool(int(_num(key, 0)))
    except Exception:
        return False


def _playerClassNow():
    try:
        vehicle = BigWorld.player().getVehicleAttached()
        if vehicle is None:
            return None
        return _classOf(vehicle.typeDescriptor)
    except Exception:
        return None


def applyNoRenderClamp():
    """按当前车型决定去不去掉渲染裁剪：火炮开，其他系看作弊开关。"""
    try:
        from gui.mods.offhangar2 import config
    except Exception:
        return []

    if _origRender[0] is None:
        _origRender[0] = getattr(config, 'SPOTTING_MAX_RENDER', 565.0)

    cls = _playerClassNow()
    allowed = (cls == 'spg') or _sightBypassOn(cls)
    target = 0.0 if allowed else _origRender[0]

    changed = []
    for name in _SPOTTING_NAMES:
        try:
            old = getattr(config, name, None)
            if old != target:
                setattr(config, name, target)
                changed.append(u'%s %r -> %r (%s)' % (name, old, target, cls or '?'))
        except Exception:
            _oops('noRenderClamp.set')
    if changed:
        _info('sight: %s', (u'; ').join(changed))
        _spottingApplied[0] = True
    return changed


# ---------------------------------------------------------------------------
# 火炮车体自动跟随炮塔转向（合并自 03_火炮车体_自动跟随炮塔转向.wotmod）
#
# 原版 WOT 在瞄准点超出火炮身管射界时，会让车体自己转过去。离线版里这个
# 活儿本来归服务器，offhangar2 只给被驾驶的 bot 实现了，玩家的火炮不会转。
# 这里在客户端把规则补回来：炮塔顶到射界边缘 = 玩家还在往外推，车体就该跟。
#
# 开关：AI_FIX_SPG_HULL_TURN（默认开）
# 调试：AI_FIX_SPG_TRACE（默认关，开了会刷日志）
# ---------------------------------------------------------------------------
_spgTraceOn = [None]


def _spgTraceEnabled():
    if _spgTraceOn[0] is None:
        try:
            _spgTraceOn[0] = bool(int(_num('AI_FIX_SPG_TRACE', 0)))
        except Exception:
            _spgTraceOn[0] = False
    return _spgTraceOn[0]


def _spgEnabled():
    try:
        return bool(int(_num('AI_FIX_SPG_HULL_TURN', 1)))
    except Exception:
        return True


import math
import sys

import BigWorld

VERSION = '3.0'

# ENABLE 改成运行时读 config（见 _spgEnabled）
# Control modes in which the hull may turn by itself.  'strategic' is the SPG
# top-down view, 'arty' the name some builds use for the same thing.
MODES = ('strategic', 'arty')
# The gun counts as pinned on its stop within this many radians of the edge.
ENTER_EDGE = 0.010
# The hull keeps turning until the gun has this much room again.  Larger than
# ENTER_EDGE, otherwise the loop re-engages on its own release angle.
EXIT_EDGE = 0.040
# Flip the hull rotation if it ever turns away from the aim point.
INVERT_DIRECTION = False
# Seconds of a rotation command with no hull movement before the direct yaw
# actuator is used, in case the physics path refuses the direction.
STALL_TIMEOUT = 0.6
# Hard cap on a single rotation, so a frozen signal cannot spin the hull.
MAX_TURN_TIME = 3.0
# Quiet period after a forced release.
COOLDOWN = 0.5
# Assumed traverse rate when the descriptor gives nothing usable (rad/s).
FALLBACK_RATE = 0.25
# Diagnostics.
# TRACE 改成运行时读 config（见 _spgTraceEnabled）
TRACE_PERIOD = 0.5
# How often to look for the framework's drive module before it is loaded.
POLL_PERIOD = 3.0

_spgState = {
    'engaged': 0,
    'vid': None,
    'lastYaw': None,
    'still': 0.0,
    'since': 0.0,
    'cool': 0.0,
    'lastTrace': 0.0,
    'arcLogged': None,
    'warned': False,
    'direct': False,
}
_spgInstall = {'done': False, 'patched': None, 'waiting': False}


def _spgNow():
    try:
        return BigWorld.time()
    except Exception:
        return 0.0


def _spgInfo(msg, *args):
    if not _spgTraceEnabled():
        return
    try:
        from gui.mods.offhangar2 import log
        log.info('spg-rotate: ' + msg, *args)
    except Exception:
        pass


def _spgWrap(angle):
    twoPi = 2.0 * math.pi
    return (angle + math.pi) % twoPi - math.pi


def _spgPlan(turretYaw, lo, hi, engaged):
    """+1 turn right, -1 turn left, 0 hold.

    `turretYaw` is the gun angle relative to the hull, clamped by the client to
    [lo, hi].  Sitting on the upper stop means the player is aiming further
    right than the gun can reach, so the hull has to follow, and the reverse on
    the lower stop.  Once a turn is running it continues until the gun has
    EXIT_EDGE of room again, which it gets as soon as the hull comes round.
    """
    if INVERT_DIRECTION:
        turretYaw = -turretYaw
        lo, hi = -hi, -lo
    if engaged:
        if turretYaw > hi - EXIT_EDGE:
            return 1
        if turretYaw < lo + EXIT_EDGE:
            return -1
        return 0
    if turretYaw > hi - ENTER_EDGE:
        return 1
    if turretYaw < lo + ENTER_EDGE:
        return -1
    return 0


def _spgLimitsOf(vehicle):
    """The signed traverse arc, (lo, hi), exactly as the client uses it."""
    descr = getattr(vehicle, 'typeDescriptor', None)
    gun = getattr(descr, 'gun', None) if descr is not None else None
    limits = getattr(gun, 'turretYawLimits', None)
    if not limits:
        return None
    try:
        lo = float(limits[0])
        hi = float(limits[1])
    except Exception:
        return None
    if lo > hi:
        lo, hi = hi, lo
    if hi - lo < 1e-4 or hi - lo > math.pi:
        return None
    return lo, hi


def _spgModeOf(avatar):
    handler = getattr(avatar, 'inputHandler', None)
    if handler is None:
        return None
    return getattr(handler, 'ctrlModeName', None)


def _spgPlayerState(drive, avatar):
    vid = getattr(drive, '_playerID', None)
    if vid is None:
        vid = getattr(avatar, 'playerVehicleID', None)
    if vid is None:
        return None, None
    return vid, drive._states.get(vid)


def _spgTurretYawOf(avatar):
    """Gun angle relative to the hull, as the client keeps it."""
    rotator = getattr(avatar, 'gunRotator', None)
    if rotator is None:
        return None
    try:
        value = getattr(rotator, 'turretYaw', None)
        if value is not None:
            return float(value)
    except Exception:
        pass
    return None


def _spgMarkerBearing(avatar, pos, hullYaw):
    """Fallback signal: world bearing of the marker point relative to the hull."""
    rotator = getattr(avatar, 'gunRotator', None)
    if rotator is None or pos is None:
        return None
    try:
        marker = rotator.markerInfo
        point = marker[0] if marker is not None else None
    except Exception:
        point = None
    if point is None:
        return None
    try:
        dx = float(point.x) - pos[0]
        dz = float(point.z) - pos[1]
    except Exception:
        return None
    if dx * dx + dz * dz < 25.0:
        return None
    return _spgWrap(math.atan2(dx, dz) - hullYaw)


def _spgHullYaw(vehicle, state):
    """Hull yaw as drive integrates it - the value the pose is written from."""
    try:
        return _spgWrap(float(state.yaw))
    except Exception:
        pass
    try:
        return _spgWrap(float(vehicle.yaw))
    except Exception:
        pass
    return 0.0


def _spgHullPos(state):
    point = getattr(state, 'position', None)
    if point is None:
        return None
    try:
        return (float(point.x), float(point.z))
    except Exception:
        return None


def _spgRateOf(state):
    try:
        rate = abs(float(getattr(state, 'rotationLimit', 0.0) or 0.0))
    except Exception:
        rate = 0.0
    if rate < 0.02 or rate > 3.0:
        return FALLBACK_RATE
    return rate


def _spgDtOf(state):
    try:
        dt = float(getattr(state, 'stepPeriod', 0.0) or 0.0)
    except Exception:
        dt = 0.0
    if dt <= 0.0:
        dt = 0.02
    return dt


def _spgSwing(state, direction, dt):
    """Ask the hull to turn.  Falls back to writing state.yaw when ignored."""
    rate = _spgRateOf(state)
    if not _spgState['direct']:
        state.rotationDir = direction
        return
    # Direct actuator: drive poses the hull from state.yaw, so move it here.
    # rotationSpeed stays zero so the drive integration does not add a second
    # rotation on top of this one.
    state.yaw = _spgWrap(float(getattr(state, 'yaw', 0.0)) + direction * rate * dt)
    state.rotationSpeed = 0.0
    state.rotationDir = 0


def _spgApply(drive):
    """Called just before the drive physics pass, so our value is the one used."""
    if not _spgEnabled():
        return
    avatar = BigWorld.player()
    if avatar is None:
        return
    mode = _spgModeOf(avatar)
    if mode not in MODES:
        if _spgState['engaged']:
            _spgRelease(drive, 'mode %r' % (mode,))
        return
    vid, state = _spgPlayerState(drive, avatar)
    if state is None or not getattr(state, 'running', False):
        if _spgState['engaged']:
            _spgRelease(drive, 'no driven state')
        return
    try:
        manual = drive._autoRot.get('manual', 0)
    except Exception:
        manual = 0
    if manual:
        if _spgState['engaged']:
            _spgRelease(drive, 'manual steer')
        return
    vehicle = BigWorld.entity(vid)
    if vehicle is None or not _spgAlive(vehicle):
        if _spgState['engaged']:
            _spgRelease(drive, 'vehicle gone')
        return
    limits = _spgLimitsOf(vehicle)
    if limits is None:
        if not _spgState['warned']:
            _spgState['warned'] = True
            _spgInfo('no usable turretYawLimits on %s - hull autorotation inactive',
                  getattr(getattr(vehicle, 'typeDescriptor', None), 'name', '?'))
        return
    lo, hi = limits
    if _spgState['arcLogged'] != limits:
        _spgState['arcLogged'] = limits
        _spgInfo('%s traverse arc lo=%.4f hi=%.4f (%+.1f/+%.1f deg)',
              getattr(getattr(vehicle, 'typeDescriptor', None), 'name', '?'),
              lo, hi, math.degrees(lo), math.degrees(hi))
    hullYaw = _spgHullYaw(vehicle, state)
    pos = _spgHullPos(state)
    turretYaw = _spgTurretYawOf(avatar)
    source = 'gun'
    if turretYaw is None:
        turretYaw = _spgMarkerBearing(avatar, pos, hullYaw)
        source = 'marker'
    if turretYaw is None:
        if _spgState['engaged']:
            _spgRelease(drive, 'no gun angle')
        return
    now = _spgNow()
    dt = _spgDtOf(state)
    deltaYaw = 0.0
    if _spgState['engaged'] and _spgState['lastYaw'] is not None:
        deltaYaw = _spgWrap(hullYaw - _spgState['lastYaw'])
    _spgState['lastYaw'] = hullYaw
    if not _spgState['engaged'] and now < _spgState['cool']:
        return
    direction = _spgPlan(turretYaw, lo, hi, bool(_spgState['engaged']))
    previous = _spgState['engaged']
    if direction:
        if not previous:
            _spgState['since'] = now
            _spgState['still'] = 0.0
        if abs(deltaYaw) > 1e-4:
            _spgState['still'] = 0.0
        else:
            _spgState['still'] += dt
        if now - _spgState['since'] > MAX_TURN_TIME:
            _spgState['cool'] = now + COOLDOWN
            _spgRelease(drive, 'turn time limit', quiet=True)
            _spgInfo('released for %s (%.1fs limit, gun still on the stop at %.3f)',
                  vid, MAX_TURN_TIME, turretYaw)
            direction = 0
        elif _spgState['still'] >= STALL_TIMEOUT and not _spgState['direct']:
            _spgState['direct'] = True
            _spgState['still'] = 0.0
            _spgInfo('hull ignored the rotation command for %.1fs - switching to '
                  'the direct yaw actuator (rotationLimit=%.3f)',
                  STALL_TIMEOUT, _spgRateOf(state))
    if direction:
        _spgSwing(state, direction, dt)
    elif previous:
        state.rotationDir = 0
    _spgState['engaged'] = direction
    _spgState['vid'] = vid
    if direction != previous:
        if direction:
            _spgInfo('turning %s for %s (%s=%.3f lo=%.3f hi=%.3f)',
                  'right' if direction > 0 else 'left', vid, source,
                  turretYaw, lo, hi)
        else:
            _spgInfo('released for %s (%s=%.3f inside lo=%.3f hi=%.3f)',
                  vid, source, turretYaw, lo, hi)
        _spgState['lastTrace'] = now
    elif now - _spgState['lastTrace'] >= TRACE_PERIOD:
        _spgState['lastTrace'] = now
        _spgInfo('mode=%s %s=%.3f lo=%.3f hi=%.3f dir=%d hullYaw=%.3f '
              'rotSpeed=%.3f%s',
              mode, source, turretYaw, lo, hi, direction, hullYaw,
              float(getattr(state, 'rotationSpeed', 0.0)),
              ' DIRECT' if _spgState['direct'] else '')


def _spgRelease(drive, why, quiet=False):
    try:
        vid = _spgState['vid']
        if vid is not None:
            st = drive._states.get(vid)
            if st is not None:
                st.rotationDir = 0
    except Exception:
        pass
    if not quiet:
        _spgInfo('released (%s)', why)
    _spgState['engaged'] = 0


def _spgAlive(vehicle):
    try:
        return bool(vehicle.isAlive())
    except Exception:
        return True


def _spgSchedule():
    """Poll for the framework's drive module instead of importing it early."""
    if _spgInstall['done'] or _spgInstall['waiting']:
        return
    _spgInstall['waiting'] = True
    BigWorld.callback(POLL_PERIOD, _spgPoll)


def _spgPoll():
    _spgInstall['waiting'] = False
    _spgTryInstall()


def _spgTryInstall():
    if _spgInstall['done']:
        return
    drive = sys.modules.get('gui.mods.offhangar2.drive')
    if drive is None:
        _spgSchedule()
        return
    original = getattr(drive, '_origTick', None)
    if original is None:
        _spgSchedule()
        return
    if _spgInstall['patched'] is not None and original is _spgInstall['patched']:
        return
    real = original

    def patched():
        try:
            _spgApply(drive)
        except Exception:
            try:
                from gui.mods.offhangar2 import log
                log.exc('spg-rotate: apply')
            except Exception:
                pass
        return real()

    drive._origTick = patched
    drive._spgRotatePatched = True
    _spgInstall['patched'] = patched
    _spgInstall['done'] = True
    _spgInfo('hull autorotation ready (v%s, modes=%s)', VERSION, ','.join(MODES))


def init():
    _spgTryInstall()
    return


def fini():
    try:
        drive = sys.modules.get('gui.mods.offhangar2.drive')
        if drive is not None and getattr(drive, '_spgRotatePatched', False):
            drive._spgRotatePatched = False
    except Exception:
        pass
    _spgState['engaged'] = 0
    return


def _wrapEconomy(original):
    """结算收益：伤害/击杀按配置的系数给银币和经验。"""
    def _economy(stats, isWin=False, typeCompDescr=0, *args, **kwargs):
        try:
            from gui.mods.offhangar2 import config, results

            damage = int(stats.get('damageDealt', 0) or 0)
            kills = int(stats.get('kills', 0) or 0)
            blocked = int(stats.get('blocked', 0) or 0)
            spotted = int(stats.get('spotted', 0) or 0)

            per_dmg_cr = _num('AI_FIX_CREDITS_PER_DAMAGE', 50.0)
            per_kill_cr = _num('AI_FIX_CREDITS_PER_KILL', 5000.0)
            per_dmg_xp = _num('AI_FIX_XP_PER_DAMAGE', 1.5)
            per_kill_xp = _num('AI_FIX_XP_PER_KILL', 200.0)

            base_xp = (int(config.RESULTS_XP_BASE)
                       + damage * per_dmg_xp
                       + kills * per_kill_xp
                       + int(blocked * 0.02)
                       + spotted * 10)
            xp = int(base_xp * 1.5) if isWin else int(base_xp)

            base_credits = (int(config.RESULTS_CREDITS_BASE)
                            + damage * per_dmg_cr
                            + kills * per_kill_cr
                            + spotted * 500)
            credits = int(base_credits * 1.2) if isWin else int(base_credits)

            if typeCompDescr:
                try:
                    is_prem, is_special, level = results._isVehiclePremium(typeCompDescr)
                    if is_prem:
                        credits = int(credits * 1.5)
                        bonus = {10: 1.05, 9: 1.05, 8: 1.1, 7: 1.2, 6: 1.3,
                                 5: 1.4, 4: 1.5, 3: 1.5, 2: 1.5, 1: 1.5}.get(level, 1.1)
                        xp = int(xp * bonus)
                    elif is_special:
                        credits = int(credits * 1.1)
                        xp = int(xp * 1.05)
                except Exception:
                    pass

            try:
                credits, xp = results._applyPace(credits, xp, typeCompDescr)
            except Exception:
                pass

            return (int(credits), int(xp))
        except Exception:
            _oops('economy')
            return original(stats, isWin, typeCompDescr, *args, **kwargs)

    return _economy


VEHICLE_LIST_NAME = 'oh2_vehicle_list.json'
_PRICE_TABLE = [None]
_GUN_DBG = [False, False]


def exportVehicleCatalog():
    """把游戏里全部车型导成 JSON（图鉴补全用）。"""
    try:
        import json
        from items import vehicles as _veh
        try:
            from items import nations as _nations
            nationNames = list(_nations.NAMES)
        except Exception:
            nationNames = ['ussr', 'germany', 'usa', 'china', 'france', 'uk', 'japan',
                           'czech', 'sweden', 'poland', 'italy']

        out = []
        total = 0
        for nid in range(len(nationNames)):
            try:
                lst = _veh.g_list.getList(nid)
            except Exception:
                lst = None
            if not lst:
                continue
            total += len(lst)
            for vid, descr in list(lst.items()):
                try:
                    cd = int(descr.compactDescr)
                    vt = _veh.getVehicleType(cd)
                    tags = [str(t) for t in (getattr(descr, 'tags', None) or ())]
                    rec = {
                        'nation': nationNames[nid],
                        'typeName': str(getattr(descr, 'name', '') or ''),
                        'level': int(getattr(descr, 'level', 0) or 0),
                        'tags': tags,
                        'compactDescr': cd,
                        'userString': str(getattr(vt, 'userString', '') or ''),
                        'premium': bool(getattr(vt, 'isPremium', False)),
                        'classTag': str(getattr(vt, 'classTag', '') or ''),
                    }
                    try:
                        hp = int(getattr(vt, 'armorMaxHealth', 0) or 0)
                        hull0 = None
                        if hp <= 0:
                            hulls = getattr(vt, 'hulls', None) or {}
                            if hulls:
                                hull0 = hulls[0] if not hasattr(hulls, 'values') else list(hulls.values())[0]
                                if isinstance(hull0, dict):
                                    hp = int(hull0.get('maxHealth', 0) or 0)
                                else:
                                    hp = int(getattr(hull0, 'maxHealth', 0) or 0)
                        if hp <= 0:
                            hp = int(getattr(vt, 'maxHealth', 0) or 0)
                        rec['health'] = hp
                        try:
                            if hull0 is None:
                                hulls = getattr(vt, 'hulls', None) or {}
                                hull0 = (hulls[0] if not hasattr(hulls, 'values') else list(hulls.values())[0]) if hulls else None
                            pa = getattr(hull0, 'primaryArmor', None) if hull0 is not None else None
                            if pa is not None:
                                if isinstance(pa, dict):
                                    vals = [pa.get('front', 0), pa.get('sides', 0), pa.get('rear', 0)]
                                else:
                                    vals = [pa[0], pa[1], pa[2]]
                                rec['armorFront'] = float(vals[0])
                                rec['armorSide'] = float(vals[1])
                                rec['armorBack'] = float(vals[2])
                        except Exception:
                            _oops('exportVehicleCatalog.armor')
                    except Exception:
                        _oops('exportVehicleCatalog.health')
                    try:
                        sl = getattr(vt, 'speedLimits', None) or (0, 0)
                        rec['speedForward'] = round(float(sl[0]) * 3.6, 1)
                        rec['speedBackward'] = round(float(sl[1]) * 3.6, 1)
                    except Exception:
                        pass
                    try:
                        if _PRICE_TABLE[0] is None:
                            _PRICE_TABLE[0] = {}
                            try:
                                from gui.mods.offhangar2 import shop as _shop
                                _PRICE_TABLE[0] = _shop.realPrices() or {}
                                _info('vehicle catalog: price table %d rows', len(_PRICE_TABLE[0]))
                            except Exception:
                                _oops('exportVehicleCatalog.priceTable')
                        _known = _PRICE_TABLE[0].get(cd)
                        if _known is not None:
                            _cr, _au = _known
                            rec['price'] = int(_cr or 0)
                            rec['goldPrice'] = int(_au or 0)
                    except Exception:
                        _oops('exportVehicleCatalog.price')

                    try:
                        _mods = {}

                        def _label(o):
                            try:
                                u = getattr(o, 'userString', None)
                                if u:
                                    return str(u)
                            except Exception:
                                pass
                            try:
                                return str(getattr(o, 'name', '') or '')
                            except Exception:
                                return ''

                        def _f(o, name, default=0.0):
                            try:
                                v = getattr(o, name, None)
                                if v is None:
                                    return default
                                return float(v)
                            except Exception:
                                return default

                        _turrets = []
                        _gun_objs = []
                        _turrets_detail = []
                        try:
                            for _t in (getattr(vt, 'turrets', None) or ()):
                                _td = _t[0] if isinstance(_t, (tuple, list)) else _t
                                _tn = _label(_td)
                                if _tn:
                                    _turrets.append(_tn)
                                _gl = _t[1] if isinstance(_t, (tuple, list)) and len(_t) > 1 else None
                                if not _gl:
                                    _gl = getattr(_td, 'guns', None)
                                for _g in (_gl or ()):
                                    if _g not in _gun_objs:
                                        _gun_objs.append(_g)
                                _pa = getattr(_td, 'primaryArmor', None)
                                _ta = [0.0, 0.0, 0.0]
                                if isinstance(_pa, (tuple, list)):
                                    for _i in range(min(3, len(_pa))):
                                        try:
                                            _ta[_i] = float(_pa[_i])
                                        except Exception:
                                            pass
                                elif _pa is not None:
                                    try:
                                        _ta = [float(_pa)] * 3
                                    except Exception:
                                        pass
                                _turrets_detail.append({
                                    'name': _tn,
                                    'armor': _ta[0],
                                    'armorSide': _ta[1],
                                    'armorBack': _ta[2],
                                    'hp': int(_f(_td, 'maxHealth')),
                                })
                        except Exception:
                            pass

                        _guns_detail = []
                        for _g in _gun_objs[:12]:
                            _rec = {'name': _label(_g)}
                            try:
                                _rec['reload'] = round(_f(_g, 'reloadTime'), 2)
                                _rec['dispersion'] = round(_f(_g, 'dispersion'), 3)
                                _rec['aimTime'] = round(_f(_g, 'aimingTime'), 2)
                            except Exception:
                                pass
                            try:
                                _shots = getattr(_g, 'shots', None) or []
                                if _shots:
                                    _s0 = _shots[0]
                                    _pp = getattr(_s0, 'piercingPower', None)
                                    if _pp is not None:
                                        _rec['pierce'] = int(_pp[0] if isinstance(_pp, (tuple, list)) else _pp)
                                    _sh = getattr(_s0, 'shell', None)
                                    if _sh is not None:
                                        _am = getattr(_sh, 'armorDamage', None)
                                        if _am is not None:
                                            _rec['damage'] = int(_am[0] if isinstance(_am, (tuple, list)) else _am)
                                    _rec['speed'] = int(_f(_s0, 'speed'))
                            except Exception:
                                pass
                            if _rec.get('name'):
                                _guns_detail.append(_rec)

                        _mods['turrets'] = _turrets[:8]
                        _mods['guns'] = [g['name'] for g in _guns_detail][:12]
                        for _key, _attr in (('chassis', 'chassis'), ('engines', 'engines'), ('radios', 'radios')):
                            _names = []
                            try:
                                _coll = getattr(vt, _attr, None) or ()
                                for _it in (list(_coll.values()) if hasattr(_coll, 'values') else list(_coll)):
                                    _n = _label(_it)
                                    if _n and _n not in _names:
                                        _names.append(_n)
                            except Exception:
                                pass
                            _mods[_key] = _names[:10]
                        _engine_detail = []
                        try:
                            _ee = getattr(vt, 'engines', None) or ()
                            for _e0 in (list(_ee.values()) if hasattr(_ee, 'values') else list(_ee))[:6]:
                                _pw = _f(_e0, 'power')
                                if _pw > 5000:
                                    _pw = _pw / 735.5
                                _engine_detail.append({
                                    'name': _label(_e0),
                                    'power': int(round(_pw)),
                                })
                        except Exception:
                            _oops('exportVehicleCatalog.engines')

                        _radio_detail = []
                        try:
                            _rr = getattr(vt, 'radios', None) or ()
                            for _r0 in (list(_rr.values()) if hasattr(_rr, 'values') else list(_rr))[:6]:
                                _radio_detail.append({
                                    'name': _label(_r0),
                                    'distance': int(_f(_r0, 'distance')),
                                })
                        except Exception:
                            _oops('exportVehicleCatalog.radios')

                        if _engine_detail:
                            _mods['engineDetail'] = _engine_detail
                        if _radio_detail:
                            _mods['radioDetail'] = _radio_detail

                        _chassis_detail = []
                        try:
                            _cc = getattr(vt, 'chassis', None) or ()
                            for _c0 in (list(_cc.values()) if hasattr(_cc, 'values') else list(_cc))[:4]:
                                _res = getattr(_c0, 'terrainResistance', None) or ()
                                _rl = [0.0, 0.0, 0.0]
                                if isinstance(_res, (tuple, list)):
                                    for _i in range(min(3, len(_res))):
                                        try:
                                            _rl[_i] = round(float(_res[_i]), 2)
                                        except Exception:
                                            pass
                                _chassis_detail.append({
                                    'name': _label(_c0),
                                    'rotation': round(_f(_c0, 'rotationSpeed') * 57.2958, 1),
                                    'resHard': _rl[0],
                                    'resMedium': _rl[1],
                                    'resSoft': _rl[2],
                                    'weight': int(_f(_c0, 'weight')),
                                })
                        except Exception:
                            _oops('exportVehicleCatalog.chassis')

                        if _chassis_detail:
                            _mods['chassisDetail'] = _chassis_detail
                        if _guns_detail:
                            _mods['gunDetail'] = _guns_detail
                        if _turrets_detail:
                            _mods['turretDetail'] = _turrets_detail
                        if any(_mods.values()):
                            rec['modules'] = _mods
                    except Exception:
                        _oops('exportVehicleCatalog.modules')

                    out.append(rec)
                except Exception:
                    continue

        try:
            with open(VEHICLE_LIST_NAME, 'w') as fp:
                json.dump({'count': len(out), 'vehicles': out}, fp)
        except Exception:
            _oops('exportVehicleCatalog.write')
        _info('vehicle catalog exported: %d / %d', len(out), total)
    except Exception:
        _oops('exportVehicleCatalog')


VEHICLES_NAME = 'oh2_vehicles.json'


_vehRetry = [0]

def exportVehicles():
    """把玩家车库导成 JSON，给启动器的车型选择用。"""
    try:
        import json
        import os
        from gui.mods.offhangar2 import account_data
        from items import vehicles as _veh

        owned = []
        try:
            acc = account_data.getAccount()
            garage = getattr(acc, 'vehicles', None) or {}
            _info('garage export: %d entries', len(garage))
            for cd in list(garage.keys()):
                try:
                    vt = _veh.getVehicleType(cd)
                except Exception:
                    continue
                owned.append({
                    'typeName': str(getattr(vt, 'typeName', None) or cd),
                    'userString': str(getattr(vt, 'userString', '') or ''),
                    'level': int(getattr(vt, 'level', 0) or 0),
                    'compactDescr': int(cd),
                })
        except Exception:
            _oops('exportVehicles.garage')

        # 同一个车型可能有多个 compactDescr，按 typeName 去重
        unique = {}
        for item in owned:
            key = (item['userString'], item['level'])
            if key not in unique:
                unique[key] = item
        owned = list(unique.values())

        owned.sort(key=lambda x: (-x['level'], x['userString']))

        data = {
            'owned': owned,
            'all': [],
            'unlockAll': bool(int(_num('ACCOUNT_UNLOCK_ALL', 0) or 0)),
            'granted': [],
        }

        path = os.path.join(os.getcwd(), VEHICLES_NAME)
        handle = open(path, 'w')
        try:
            handle.write(json.dumps(data, ensure_ascii=False, indent=1))
        finally:
            handle.close()
        _info('vehicles exported: %d owned', len(owned))
        return data
    except Exception:
        _oops('exportVehicles')
        return None
# ---------------------------------------------------------------------------
# bot 不开火（配置 BOTS_SHOOT）
#
# OH2 自己只在 _Wanderer.__call__ 里读这个键，实际开火路径是 shooting.fireAt，
# 所以光写配置不生效。这里直接包住 fireAt：配置为假时直接返回，不开炮。
# ---------------------------------------------------------------------------
def _botsMayShoot():
    try:
        return bool(_flag('BOTS_SHOOT', True))
    except Exception:
        return True


# ---------------------------------------------------------------------------
# 全体敌人血量压到 5%（K）
#
# 复用已经验证可用的 shooting.applyDamage：算出"当前血量 - 5% 上限"的差值，
# 一次性打掉，血量就落到 5%。比"点燃"简单，也不需要火焰特效。
# ---------------------------------------------------------------------------
def _healthOf(entity):
    """返回 (当前血量, 上限)。取不到就返回 (None, None)。"""
    cur = None
    maxh = None
    for src in ('health', 'curHealth'):
        try:
            v = getattr(entity, src, None)
            if isinstance(v, (int, long, float)):
                cur = int(v)
                break
        except Exception:
            pass
    try:
        h = getattr(entity, 'health', None)
        if h is not None and not isinstance(h, (int, long, float)):
            for src in ('health', 'curHealth'):
                v = getattr(h, src, None)
                if isinstance(v, (int, long, float)):
                    cur = int(v)
                    break
    except Exception:
        pass
    try:
        descr = getattr(entity, 'typeDescriptor', None)
        if descr is not None:
            m = getattr(descr, 'maxHealth', None)
            if isinstance(m, (int, long, float)):
                maxh = int(m)
    except Exception:
        pass
    return (cur, maxh)


def _weakenEnemies():
    """把所有敌人的血量压到上限的 5%（照搬 F9 的写法，只是不判死）。"""
    if not _flag('AI_FIX_WEAKEN_ENABLED', True):
        return 0
    try:
        from constants import ATTACK_REASON, ATTACK_REASON_INDICES
        avatar = BigWorld.player()
        arena = getattr(avatar, 'arena', None)
        if arena is None:
            _info('weaken: no arena')
            return 0
        playerTeam = int(getattr(avatar, 'team', 1) or 1)
        playerVehID = int(getattr(avatar, 'playerVehicleID', 0) or 0)

        reason = None
        for name in ('SHOT', 'ARTILLERY_SHOT', 'DAMAGE'):
            try:
                reason = ATTACK_REASON_INDICES[getattr(ATTACK_REASON, name)]
                break
            except Exception:
                continue
        if reason is None:
            reason = ATTACK_REASON_INDICES[ATTACK_REASON.CGF_WORLD]

        hit = 0
        dealt = 0
        for vehID, info in list(getattr(arena, 'vehicles', {}).items()):
            try:
                if int(info.get('team', 0)) == playerTeam:
                    continue
                if not info.get('isAlive'):
                    continue
                vehicle = BigWorld.entity(vehID)
                if vehicle is None or not vehicle.isAlive():
                    continue

                old = int(vehicle.health)
                maxh = old
                try:
                    descr = getattr(vehicle, 'typeDescriptor', None)
                    if descr is not None:
                        m = getattr(descr, 'maxHealth', None)
                        if m:
                            maxh = int(m)
                except Exception:
                    pass

                target = max(1, int(maxh * _weakenPercent() / 100.0))
                if old <= target:
                    continue

                vehicle.health = target
                try:
                    vehicle.onHealthChanged(target, old, playerVehID, reason, 0)
                except Exception:
                    pass

                dealt += (old - target)
                hit += 1
            except Exception:
                continue

        if hit:
            _cheatStats['damage'] += dealt
            _info('weaken: %d enemy vehicle(s) cut to 5%% HP, +%d damage', hit, dealt)
        else:
            _info('weaken: nothing to weaken')
        return hit
    except Exception:
        _oops('weakenEnemies')
        return 0
def _weakenPercent():
    """削血后保留的百分比，默认 5，限制在 1~95。"""
    try:
        p = _num('AI_FIX_WEAKEN_PCT', 5.0)
        if p < 1.0:
            p = 1.0
        if p > 95.0:
            p = 95.0
        return p
    except Exception:
        return 5.0


def _weakenKeys():
    """返回要监听的键值集合：配置里写的名字；没配就用 KEY_F10。"""
    names = []
    try:
        raw = _cfg('AI_FIX_WEAKEN_KEY', 'KEY_F10')
        if isinstance(raw, (str, unicode)):
            for part in str(raw).replace(' ', '').split(','):
                if part:
                    names.append(part.upper())
    except Exception:
        pass
    if not names:
        names.append('KEY_F10')

    values = []
    for n in names:
        if not n.startswith('KEY_'):
            n = 'KEY_' + n
        values.append(_keyValue(n, -1))
    return values


def _keyValue(name, fallback):
    """把 Keys.KEY_XXX 解析成 handleKey 里比较用的数值。"""
    try:
        import Keys
        v = getattr(Keys, name, None)
        if v is not None:
            return int(v)
    except Exception:
        pass
    return fallback

# ---------------------------------------------------------------------------
# 卖车时把乘员退回兵营
#
# OH2 的 CMD_RETURN_CREW 是个空壳：_cmdReturnCrew 只回一个 RES_SUCCESS，
# 既不摘乘员也不改保存，于是客户端以为乘员回兵营了，实际还挂在被卖掉的
# 车上，车一删，乘员就"消失"了。
#
# 这里在它前面把乘员从车上摘下来（复用 OH2 自己的 _detachTankman），
# 再让原函数回 success。
# ---------------------------------------------------------------------------
def _returnCrewToBarracks(vehInvID):
    try:
        from gui.mods.offhangar2 import fake_server, account_data
    except Exception:
        _oops('returnCrew import')
        return 0
    try:
        account = account_data.initAccount()
    except Exception:
        _oops('returnCrew account')
        return 0
    if account is None:
        return 0

    touched = []
    moved = 0
    try:
        items = list(account.tankmen.items())
    except Exception:
        items = []
    for tmanInvID, record in items:
        try:
            vid = int(getattr(record, 'vehicleInvID', 0) or 0)
        except Exception:
            vid = 0
        if vid != vehInvID:
            continue
        try:
            fake_server._detachTankman(account, tmanInvID, touched)
            moved += 1
        except Exception:
            _oops('returnCrew detach')

    if moved:
        for holder in ('tankmen', 'vehicles'):
            try:
                getattr(account, holder).save()
            except Exception:
                pass
        _info('crew: 卖车 %s 时把 %s 名乘员退回兵营', vehInvID, moved)
    return moved

# ---------------------------------------------------------------------------
# 宝箱：保证每局至少 +1
#
# OH2 的 registerBattleResult 只在 lootboxWins 累加到 WINS_PER_BOX 时发箱，
# 但存档里 wins 的推进/清零逻辑在离线环境下会卡住，表现就是"已经有 1 个箱子
# 之后，下一局不再给"。
# 这里包一层：打完一局如果箱子数量没有增加，就补发 1 个。
# 配置 LOOTBOX_ONE_PER_BATTLE = 0 可以关掉。
# ---------------------------------------------------------------------------
def _boxCountNow():
    try:
        from gui.mods.offhangar2 import lootboxes, account_data
        account = account_data.initAccount()
        return int(lootboxes.getBoxCount(account))
    except Exception:
        return -1

def _applyWinsPerBoxFix():
    """让「几个胜场换一个箱子」按 config 的 LOOTBOX_WINS_PER_BOX 来（默认 1）。"""
    from gui.mods.offhangar2 import lootboxes

    def _one():
        try:
            n = int(_num('LOOTBOX_WINS_PER_BOX', 1))
        except Exception:
            n = 1
        return max(1, n)

    lootboxes._winsPerBox = _one

    # 旧的进度计数要清掉：原来按 5 胜一箱攒下的 wins 会让第一局一次发两个。
    try:
        from gui.mods.offhangar2 import account_data
        account = account_data.initAccount()
        if account is not None:
            wins = int(getattr(account, 'lootboxWins', 0) or 0)
            if wins != 0:
                account.lootboxWins = 0
                try:
                    account.save()
                except Exception:
                    pass
                _info('lootbox: 把旧的胜场进度 %s 清零（现在 1 胜 1 箱）', wins)
    except Exception:
        _oops('lootboxWins reset')

    return True


def _wrapBattleResult(original):
    def _battleResult(*args, **kwargs):
        before = _boxCountNow()
        result = original(*args, **kwargs)
        try:
            if not bool(int(_num('LOOTBOX_ONE_PER_BATTLE', 1))):
                return result
            after = _boxCountNow()
            if before >= 0 and after >= 0 and after <= before:
                from gui.mods.offhangar2 import lootboxes, account_data
                account = account_data.initAccount()
                added = lootboxes.grantBoxes(account, 1)
                _info('lootbox: 这局没发箱（%s -> %s），补发 %s 个',   before, after, added)
        except Exception:
            _oops('battleResult lootbox')
        return result
    return _battleResult


def _wrapReturnCrew(original):
    def _returnCrew(*args, **kwargs):
        try:
            vehInvID = 0
            if len(args) > 1 and isinstance(args[1], (list, tuple)) and args[1]:
                vehInvID = int(args[1][0])
            elif len(args) > 1:
                vehInvID = int(args[1])
            if vehInvID:
                _returnCrewToBarracks(vehInvID)
        except Exception:
            _oops('returnCrew')
        return original(*args, **kwargs)
    return _returnCrew


def _wrapFireAt(original):
    def _fireAt(*args, **kwargs):
        # 玩家自己的开火永远放行：这个开关只管 bot。
        try:
            if _isPlayerVehicle(args[0] if args else None):
                return original(*args, **kwargs)
        except Exception:
            pass
        if not _botsMayShoot():
            return None
        return original(*args, **kwargs)
    return _fireAt


def _isPlayerVehicle(vehicle):
    """判断是不是玩家自己那台车。取不到就当不是，别误伤 bot。"""
    try:
        vid = getattr(vehicle, 'id', None)
        if vid is None:
            return False
        avatar = BigWorld.player()
        mine = getattr(avatar, 'playerVehicleID', None)
        if mine is None:
            return False
        return int(vid) == int(mine)
    except Exception:
        return False


_CREW_REQ = 'oh2_crew_request.json'
_CREW_RES = 'oh2_crew_result.json'
_crewReqBusy = [False]
_crewRequestTimer = [None]


def _applyFemaleCrewAll(tag, whole):
    try:
        from gui.mods.offhangar2 import recruits, account_data
    except Exception:
        _oops('crew import')
        return -1
    try:
        acc = account_data.getAccount()
        vehicles = list(acc.vehicles.keys()) if acc is not None else []
    except Exception:
        _oops('crew account')
        return -1
    done = 0
    for inv in vehicles:
        try:
            if recruits.applySpecialCrew(int(inv), tag, whole, None):
                done += 1
        except Exception:
            pass
    _info('crew: 批量换乘员 tag=%s 车辆数=%s 成功=%s', tag, len(vehicles), done)
    return done


def _applyCrewVoice(request):
    """按启动器给的请求，把某个语音组应用到那台车的车长。"""
    try:
        import json
        from gui.mods.offhangar2 import recruits
        with open(request, 'r') as fp:
            data = json.load(fp) or {}
        vehicle = int(data.get('vehicle') or 0)
        tag = str(data.get('tag') or '')
        if not vehicle or not tag:
            _info('crew: 请求缺 vehicle/tag')
            return 0
        ok = recruits.applySpecialCrew(vehicle, tag, True, None)
        _info('crew: 给车辆 %s 应用语音组 %s -> %s', vehicle, tag, ok)
        return 1 if ok else 0
    except Exception:
        _oops('applyCrewVoice')
        return -1


def _exportCrewList():
    """把兵营/车上的乘员导出成 JSON，启动器读它来显示名单。"""
    try:
        import json
        from gui.mods.offhangar2 import account_data
        account = account_data.initAccount()
        if account is None:
            return 0
        rows = []
        firstdumped = [False]
        for invID, rec in list(account.tankmen.items()):
            item = {'invID': int(invID)}
            if hasattr(rec, 'items'):
                for key, value in rec.items():
                    key = str(key)
                    if key == 'compDescr':
                        continue
                    if isinstance(value, str):
                        try:
                            value.decode('utf-8')
                            item[key] = value
                        except Exception:
                            item[key] = value.encode('base64')
                    elif isinstance(value, (int, float, bool)) or value is None:
                        item[key] = value
                    else:
                        item[key] = str(value)
                for attr in ('vehicleInvID', 'role', 'nationID', 'isFemale',
                             'firstName', 'lastName', 'iconID', 'roleLevel'):
                    try:
                        value = getattr(rec, attr)
                    except Exception:
                        continue
                    if isinstance(value, (int, float, str, bool)) or value is None:
                        item[attr] = value
                    else:
                        item[attr] = str(value)
            try:
                from items.tankmen import TankmanDescr
                descr = TankmanDescr(rec.get('compDescr'))
                try:
                    from items.tankmen import getNationConfig
                    cfg = getNationConfig(descr.nationID)
                    firsts = getattr(cfg, 'firstNames', None) or {}
                    lasts = getattr(cfg, 'lastNames', None) or {}
                    fn = firsts.get(descr.firstNameID, '')
                    ln = lasts.get(descr.lastNameID, '')
                    item['name'] = (ln + ' ' + fn).strip()
                except Exception:
                    pass

                for attr, value in vars(descr).items():
                    if isinstance(value, (int, float, str, bool)) or value is None:
                        item[str(attr)] = value
                    else:
                        item[str(attr)] = str(value)
            except Exception:
                _oops('crewDescr')

            rows.append(item)
            if not firstdumped[0]:
                firstdumped[0] = True
                try:
                    attrs = list(rec.keys()) if hasattr(rec, 'keys') else [a for a in dir(rec) if not a.startswith('_')]
                    _info('crew-dump: %s', attrs[:40])
                except Exception:
                    pass
        import codecs
        groups = []
        try:
            from gui.mods.offhangar2 import recruits
            seenNames = set()
            for nation in range(1, 12):
                try:
                    for g in recruits.specialCrews(nation) or []:
                        gname = g.get('name') or ''
                        gtag = g.get('tag') or ''
                        if not gname or gname in seenNames:
                            continue
                        seenNames.add(gname)
                        groups.append({'name': gname, 'tag': gtag})
                except Exception:
                    pass
        except Exception:
            _oops('crew groups')
        payload = {'crew': rows, 'groups': groups}

        with codecs.open('oh2_crew_list.json', 'w', 'utf-8') as fp:

            json.dump(payload, fp, ensure_ascii=False, default=str)
        return len(rows)
    except Exception:
        _oops('exportCrew')
        return -1

def _crewRequestTick():
    try:
        if _crewReqBusy[0]:
            return
        _crewReqBusy[0] = True
        try:
            import os
            import json
            if os.path.exists('oh2_crew_set.json'):
                try:
                    _applyCrewVoice('oh2_crew_set.json')
                finally:
                    try:
                        os.remove('oh2_crew_set.json')
                    except Exception:
                        pass

            if os.path.exists('oh2_vehicle_export.req'):
                try:
                    exportVehicleCatalog()
                finally:
                    try:
                        os.remove('oh2_vehicle_export.req')
                    except Exception:
                        pass

            if os.path.exists('oh2_crew_export.req'):
                try:
                    _exportCrewList()
                finally:
                    try:
                        os.remove('oh2_crew_export.req')
                    except Exception:
                        pass
            if os.path.exists(_CREW_REQ):
                data = {}
                try:
                    with open(_CREW_REQ, 'r') as fp:
                        data = json.load(fp) or {}
                except Exception:
                    data = {}
                tag = str(data.get('tag') or 'women1')
                whole = bool(data.get('wholeCrew', True))
                done = _applyFemaleCrewAll(tag, whole)
                try:
                    with open(_CREW_RES, 'w') as fp:
                        json.dump({'tag': tag, 'done': done}, fp)
                except Exception:
                    pass
                try:
                    os.remove(_CREW_REQ)
                except Exception:
                    pass
        finally:
            _crewReqBusy[0] = False
    except Exception:
        _oops('crewRequestTick')
    _crewRequestTimer[0] = BigWorld.callback(2.0, _crewRequestTick)


def _wrapBattleEnter(original):
    """进战斗时也套用一次 override。

    原来只在 init 读一次，用户在启动器里改完、游戏却已经开着，就得重启才能
    生效。进战斗时再查一遍，改完打一局就生效。
    """
    def _battleEnter(*args, **kwargs):
        try:
            applyPlayerDataOverride()

            # 诊断：记录玩家 id / 是否被误判成 bot / 哑火概率，排查"吞炮弹"
            try:
                avatar0 = BigWorld.player()
                pid0 = getattr(avatar0, 'playerVehicleID', None)
                _info('shot-diag: player=%s isBot(player)=%s teams=%s misfire=%.2f',
                      pid0, _isBot(pid0), len(getattr(bots, '_teams', {}) or {}), _misfireChance())
            except Exception:
                pass

        except Exception:
            _oops('battleEnter override')
        # 视野裁剪：每次进战斗补一次，防止被别处改回去
        try:
            applyNoRenderClamp()
        except Exception:
            _oops('battleEnter sight')

        # 下一局热重载
        try:
            data = _applyNextBattle()
            if data:
                applied = _mergeIntoConfig(data)
                _info('next battle overrides applied: %s', ', '.join([str(a) for a in applied]))
                wantMap = data.get('BATTLE_MAP')
                if wantMap:
                    # 不管调用方传没传，都用 JSON 里的地图
                    if args:
                        args = (wantMap,) + tuple(args[1:])
                    elif 'mapName' in kwargs:
                        kwargs['mapName'] = wantMap
                    else:
                        args = (wantMap,)
                    _info('next battle map forced to %r', wantMap)
        except Exception:
            _oops('battleEnter nextBattle')

        return original(*args, **kwargs)
    return _battleEnter

def _aliveCounts():
    """返回 {1: 存活数, 2: 存活数}。"""
    counts = {1: 0, 2: 0}
    try:
        for vehID, veh in getattr(BigWorld, 'entities', {}).items():
            if not getattr(veh, 'isAlive', False):
                continue
            team = bots.teamOf(vehID)
            if team in counts:
                counts[team] += 1
    except Exception:
        _oops('aliveCounts')
    return counts


def _resolveBySurvivors():
    """这局还没结算就按存活数判胜负，返回是否动过。"""
    try:
        from gui.mods.offhangar2 import battle
        watch = getattr(battle, '_endWatch', None)
        if watch is None:
            return False
        if watch.get('done'):
            return False

        counts = _aliveCounts()
        ally, enemy = counts.get(1, 0), counts.get(2, 0)
        total = ally + enemy
        if total <= 0:
            winner = 0          # 一个人都没剩，判平
        else:
            # 获胜概率 = 我方存活 / 总存活。1 打 9 就是 10%。
            import random as _random
            chance = float(ally) / float(total)
            winner = 1 if _random.random() < chance else 2

        _info('early leave: %d vs %d (win chance %.0f%%) -> winner=%d',
              ally, enemy, (100.0 * ally / total) if total else 0.0, winner)
        battle._endBattle('player left early (survivors %d vs %d)' % (ally, enemy),
                          winner, 0)
        return True
    except Exception:
        _oops('resolveBySurvivors')
        return False


BATTLE_LOG_NAME = 'oh2_battle_log.json'
BATTLE_LOG_LIMIT = 100


def _vehicleNameFromCD(compactDescr):
    try:
        from items import vehicles
        item = vehicles.getItemByCompactDescr(compactDescr)
        if item is None:
            return ''
        return getattr(item, 'userString', None) or getattr(item, 'name', '') or ''
    except Exception:
        return ''


def _battleResultCode(data):
    """把胜负 + 结束原因翻译成一个短代码，给启动器显示用。"""
    try:
        from gui.mods.offhangar2 import battle
        reason = int((getattr(battle, '_endWatch', {}) or {}).get('reason', 0) or 0)
    except Exception:
        reason = 0

    playerTeam = int(data.get('playerTeam', 1) or 1)
    winnerTeam = int(data.get('winnerTeam', 0) or 0)

    if winnerTeam == 0:
        return 'timeout_draw' if reason == 3 else 'draw'

    won = winnerTeam == playerTeam
    if reason == 2:
        return 'capture_win' if won else 'capture_loss'
    if reason == 3:
        return 'timeout_win' if won else 'timeout_loss'
    return 'destroy_win' if won else 'destroy_loss'


def _recordBattle(data):
    """把这一局写进 json，新的在前，最多 100 条。"""
    try:
        import json
        import os
        import time as _time

        playerStats = data.get('playerStats', {}) or {}
        playerTeam = int(data.get('playerTeam', 1) or 1)
        winnerTeam = int(data.get('winnerTeam', 0) or 0)

        if winnerTeam == 0:
            result = 'draw'
        elif winnerTeam == playerTeam:
            result = 'win'
        else:
            result = 'loss'

        assisted = 0
        for key in ('damageAssistedRadio', 'damageAssistedTrack', 'damageAssistedStun'):
            try:
                assisted += int(playerStats.get(key, 0) or 0)
            except (TypeError, ValueError):
                pass

        record = {
            'time': _time.strftime('%Y-%m-%d %H:%M:%S'),
            'vehicle': _vehicleNameFromCD(data.get('playerTypeCompDescr', 0)),
            'damage': int(playerStats.get('damageDealt', 0) or 0),
            'blocked': int(playerStats.get('blocked', 0) or 0),
            'assisted': assisted,
            'kills': int(playerStats.get('kills', 0) or 0),
            'destroyed': not bool(playerStats.get('_oh2ResultIsAlive', True)),
            'result': result,
            'reason': _battleResultCode(data),
        }

        path = os.path.join(os.getcwd(), BATTLE_LOG_NAME)
        entries = []
        try:
            if os.path.exists(path):
                handle = open(path, 'r')
                try:
                    raw = handle.read()
                finally:
                    handle.close()
                parsed = json.loads(raw) if raw.strip() else []
                if isinstance(parsed, list):
                    entries = parsed
        except Exception:
            entries = []

        entries.insert(0, record)
        if len(entries) > BATTLE_LOG_LIMIT:
            entries = entries[:BATTLE_LOG_LIMIT]

        handle = open(path, 'w')
        try:
            handle.write(json.dumps(entries, indent=1, sort_keys=True))
        finally:
            handle.close()

        _info('battle logged: %s %s dmg=%d blocked=%d assisted=%d reason=%s',
              record['vehicle'], record['result'], record['damage'],
              record['blocked'], record['assisted'], record['reason'])
    except Exception:
        _oops('recordBattle')


def _wrapPostBattleResults(original):
    def _postBattleResults(data, *args, **kwargs):
        # 把 F9 的伤害/击杀补进玩家统计
        try:
            stats = data.get('playerStats')
            if stats is not None and (_cheatStats['kills'] or _cheatStats['damage']):
                stats['damageDealt'] = int(stats.get('damageDealt', 0) or 0) + _cheatStats['damage']
                stats['kills'] = int(stats.get('kills', 0) or 0) + _cheatStats['kills']
                _info('cheat stats merged: +%d damage, +%d kills',
                      _cheatStats['damage'], _cheatStats['kills'])
            _cheatStats['kills'] = 0
            _cheatStats['damage'] = 0
        except Exception:
            _oops('mergeCheatStats')

        try:
            _recordBattle(data)
        except Exception:
            _oops('postBattleResults')
        return original(data, *args, **kwargs)

    return _postBattleResults


# F9 的虚拟键码（VK_F9）
_VK_F9 = 0x78
def _killAllOn():
    try:
        return bool(int(_num('AI_FIX_KILL_ALL_ENABLED', 1)))
    except Exception:
        return True


_killAllEnabled = [True]
_cheatStats = dict(kills=0, damage=0)


def _killAllEnemies():
    """把敌方所有还活着的车直接判死，算作玩家的击杀。"""
    try:
        from constants import ATTACK_REASON, ATTACK_REASON_INDICES
        avatar = BigWorld.player()
        arena = getattr(avatar, 'arena', None)
        if arena is None:
            return 0
        playerTeam = int(getattr(avatar, 'team', 1) or 1)
        playerVehID = int(getattr(avatar, 'playerVehicleID', 0) or 0)

        reason = None
        for name in ('SHOT', 'ARTILLERY_SHOT', 'DAMAGE'):
            try:
                reason = ATTACK_REASON_INDICES[getattr(ATTACK_REASON, name)]
                break
            except Exception:
                continue
        if reason is None:
            reason = ATTACK_REASON_INDICES[ATTACK_REASON.CGF_WORLD]

        killed = 0
        damage = 0
        for vehID, info in list(getattr(arena, 'vehicles', {}).items()):
            try:
                if int(info.get('team', 0)) == playerTeam:
                    continue
                if not info.get('isAlive'):
                    continue
                vehicle = BigWorld.entity(vehID)
                if vehicle is None or not vehicle.isAlive():
                    continue
                old = int(vehicle.health)
                damage += max(0, old)
                vehicle.health = 0
                try:
                    vehicle.onHealthChanged(0, old, playerVehID, reason, 0)
                except Exception:
                    pass
                info['isAlive'] = False
                info['deathInfo'] = dict(info.get('deathInfo') or {})
                killed += 1
            except Exception:
                continue

        if killed:
            _cheatStats['kills'] += killed
            _cheatStats['damage'] += damage
            _info('cheat: wiped %d enemy vehicle(s), +%d damage credited to player',
                  killed, damage)
        return killed
    except Exception:
        _oops('killAllEnemies')
        return 0


def _wrapHandleKey(original):
    def _handleKey(self, isDown, key, mods, *args, **kwargs):
        try:
            if isDown and _flag('AI_FIX_KEY_TRACE', False):
                _info('key: %s', key)
        except Exception:
            pass
        try:
            if isDown and _killAllOn():
                try:
                    import Keys
                    f9 = getattr(Keys, 'KEY_F9', 120)
                except Exception:
                    f9 = 120
                if int(key) == int(f9):
                    _killAllEnemies()
        except Exception:
            _oops('handleKey')

        # F10 = 削血（键名由 AI_FIX_WEAKEN_KEY 决定）
        try:
            if isDown:
                k = int(key)
                # F10 = 全体削血；F9 走上面的秒杀
                if k in _weakenKeys():
                    _weakenEnemies()
        except Exception:
            _oops('weaken.key')

        return original(self, isDown, key, mods, *args, **kwargs)

    return _handleKey


NEXT_BATTLE_NAME = 'oh2_next_battle.json'
MAPS_NAME = 'oh2_maps.json'


def _projectRoot():
    try:
        import os
        return os.getcwd()
    except Exception:
        return '.'


# 地图几何名 -> 中文名（从 2.3 汉化补丁 arenas.mo 提取，85 项，自动生成）
_MAP_CN = {
    u'01_karelia': u'卡累利阿',
    u'02_malinovka': u'马利诺夫卡',
    u'03_campania_big': u'坎帕尼亚',
    u'04_himmelsdorf': u'锡默尔斯多夫',
    u'05_prohorovka': u'普罗霍洛夫卡',
    u'06_ensk': u'安斯克',
    u'06_ensk_big': u'安斯克地区',
    u'07_lakeville': u'拉斯威利',
    u'08_ruinberg': u'鲁别克',
    u'08_ruinberg_sm24': u'劳尔贝格',
    u'101_dday': u'诺曼底',
    u'101_dday_sm24': u'奥马哈海滩',
    u'105_germany': u'文化之都',
    u'105_germany_sm24': u'法伦施塔特',
    u'108_normandy_nom': u'奥得河',
    u'10_hills': u'湖边的角逐',
    u'112_eiffel_tower_ctf': u'浪漫之城',
    u'114_czech': u'布拉格',
    u'115_sweden': u'冰川之地',
    u'11_murovanka': u'穆勒万卡',
    u'120_graf_zeppelin': u'努德斯卡尔',
    u'120_graf_zeppelin_scc': u'努德斯卡尔',
    u'121_lost_paradise_v': u'牡蛎湾',
    u'127_japort': u'避风港',
    u'128_last_frontier_v': u'前哨',
    u'13_erlenberg': u'埃勒斯堡',
    u'140_fall_tanks': u'老派',
    u'141_dash_to_go': u'新派',
    u'142_road_to_dash': u'缠斗派',
    u'14_siegfried_line': u'齐格菲防线',
    u'14_siegfried_line_nom': u'西部防线',
    u'14_siegfried_line_wt': u'齐格菲防线',
    u'17_munchen': u'慕尼黑',
    u'18_cliff': u'海岸争霸',
    u'19_monastery': u'小镇争夺战',
    u'208_bf_epic_normandy': u'诺曼底',
    u'209_wg_epic_suburbia': u'发电厂',
    u'210_bf_epic_desert': u'海市蜃楼',
    u'212_epic_random_valley_sm25': u'尼德堡',
    u'217_er_alaska': u'克朗代克',
    u'23_westfeld': u'韦斯特菲尔德',
    u'250_br_battle_city2-1': u'梦境之地',
    u'251_br_battle_city3': u'阿尔扎吉 4.04',
    u'252_br_battle_city4': u'菲努菲尔',
    u'28_desert': u'荒漠小镇',
    u'29_el_hallouf': u'埃里-哈罗夫',
    u'31_airfield': u'阿拉曼机场',
    u'33_fjord': u'北欧峡湾',
    u'34_redshire': u'斯特拉特福',
    u'34_redshire_wt': u'斯特拉特福',
    u'35_steppes': u'荒蛮之地',
    u'35_steppes_wt': u'荒蛮之地',
    u'36_fishing_bay': u'费舍尔湾',
    u'37_caucasus': u'胜利之门',
    u'38_mannerheim_line': u'极地冰原',
    u'44_north_america': u'里夫奥克斯',
    u'45_north_america': u'州际公路',
    u'47_canada_a': u'寂静海岸',
    u'59_asia_great_wall': u'钢铁壁垒',
    u'60_asia_miao': u'乌蒙雄山',
    u'63_tundra': u'喀秋莎',
    u'95_lost_city_ctf': u'魅影小镇',
    u'99_poland': u'斯杜季昂奇',
    u'invalid_map': u'地图无效',
    u'type/assault': u'攻防战',
    u'type/assault2': u'攻防战',
    u'type/comp7': u'天梯战',
    u'type/ctf': u'随机战',
    u'type/ctf2': u'占领模式',
    u'type/ctf30x30': u'战役模式',
    u'type/domination': u'夺旗战',
    u'type/domination30x30': u'战役模式',
    u'type/epic': u'前线模式',
    u'type/escort': u'保护模式',
    u'type/fallout': u'围猎战',
    u'type/fallout1': u'围猎战',
    u'type/fallout2': u'围猎战',
    u'type/fallout3': u'围猎战',
    u'type/fallout4': u'攻坚战',
    u'type/fallout5': u'攻坚战',
    u'type/fallout6': u'攻坚战',
    u'type/nations': u'国战',
    u'type/rts': u'战略艺术',
    u'type/rts_bootcamp': u'战略艺术',
    u'type/winback': u'热身模式',
}


def exportMaps():
    """把可用地图写成 json（带本地化名字），给启动器做下拉框。"""
    try:
        import json
        import os
        from ArenaType import g_cache
        from gui.mods.offhangar2 import config

        try:
            from helpers import i18n
            translate = i18n.makeString
        except Exception:
            translate = None

        rows = []
        seen = set()
        for at in g_cache.itervalues():
            try:
                if getattr(at, 'gameplayName', None) not in config.BATTLE_GAMEPLAYS:
                    continue
                geom = getattr(at, 'geometryName', None)
                if not geom or geom in seen:
                    continue
                seen.add(geom)

                label = _MAP_CN.get(geom)
                if not label:
                    label = geom
                    raw = getattr(at, 'name', '') or ''
                    if translate is not None and raw:
                        try:
                            text = translate(raw)
                            if text and not text.startswith('IDS_'):
                                label = text
                        except Exception:
                            pass
                rows.append({'id': geom, 'name': label})
            except Exception:
                continue

        rows.sort(key=lambda item: item['id'])
        path = os.path.join(_projectRoot(), MAPS_NAME)
        handle = open(path, 'w')
        try:
            handle.write(json.dumps(rows, ensure_ascii=False, indent=1))
        finally:
            handle.close()
        _info('maps exported: %d', len(rows))
    except Exception:
        _oops('exportMaps')


def _applyNextBattle():
    """读启动器写的下一局参数，盖到 config 上，然后删文件。"""
    try:
        import json
        import os
        path = os.path.join(_projectRoot(), NEXT_BATTLE_NAME)
        if not os.path.exists(path):
            return None

        handle = open(path, 'r')
        try:
            raw = handle.read()
        finally:
            handle.close()
        try:
            os.remove(path)
        except Exception:
            pass

        data = json.loads(raw) if raw.strip() else {}
        if not isinstance(data, dict):
            return None
        return data
    except Exception:
        _oops('applyNextBattle')
        return None


def _mergeIntoConfig(data):
    """把参数写进 config：_JSON_OVERRIDES 给 _get 用，属性给直接读的地方用。"""
    try:
        from gui.mods.offhangar2 import config
        overrides = getattr(config, '_JSON_OVERRIDES', None)
        if not isinstance(overrides, dict):
            overrides = {}
            config._JSON_OVERRIDES = overrides

        applied = []
        for key, value in data.items():
            if not key or key.startswith('_') or value is None:
                continue
            overrides[key] = value
            try:
                setattr(config, key, value)
            except Exception:
                pass
            applied.append(key)

        # 这两个是 spawnAll 直接读的派生量，必须单独盖
        for src, dst in (('BOTS_TEAM1_COUNT', 'BOTS_ALLY_COUNT'),
                         ('BOTS_TEAM2_COUNT', 'BOTS_ENEMY_COUNT')):
            if src in data:
                try:
                    setattr(config, dst, int(data[src]))
                except Exception:
                    pass
        return applied
    except Exception:
        _oops('mergeIntoConfig')
        return []


def _wrapBattleLeave(original):
    def _battleLeave(*args, **kwargs):
        # 先补胜负：玩家退出时若本局还没结算，按双方存活数判定
        try:
            _resolveBySurvivors()
        except Exception:
            _oops('battleLeave.resolve')
        result = original(*args, **kwargs)
        try:
            _awardPerBattle()
        except Exception:
            _oops('battleLeave')
        return result
    return _battleLeave

def applyPlayerDataOverride():
    """套用启动器暂存的钱包数值，然后删掉暂存文件。

    启动器不直接编辑 account.dat（pickle 里引用了游戏模块，外部重写极易
    把存档写坏）。它把新数值写到 oh2_player_data_override.json，这里
    在启动时读出来写进 account，再让 account 自己保存。
    """
    try:
        import json
        import os
        path = os.path.join(os.getcwd(), 'oh2_player_data_override.json')
        if not os.path.exists(path):
            return False

        handle = open(path, 'r')
        try:
            raw = handle.read()
        finally:
            handle.close()
        data = json.loads(raw)

        from gui.mods.offhangar2 import account_data
        acc = account_data.getAccount()

        applied = []
        # bonds 在账户里是 crystal
        for key, attr in (('credits', 'credits'), ('gold', 'gold'),
                          ('bonds', 'crystal'), ('freeXP', 'freeXP')):
            if key not in data:
                continue
            try:
                value = int(data[key])
            except (TypeError, ValueError):
                continue
            if value < 0:
                continue
            try:
                setattr(acc, attr, value)
                applied.append('%s=%d' % (attr, value))
            except Exception:
                _oops('apply override ' + attr)

        if applied:
            try:
                acc.save()
            except Exception:
                _oops('save after override')
            _info('profile override applied: %s', ', '.join(applied))
            try:
                os.remove(path)
            except Exception:
                pass
        return True
    except Exception:
        _oops('applyPlayerDataOverride')
        return False


def exportPlayerData():
    """把玩家钱包、高级账号、个人储备写成 JSON，给启动器读。"""
    try:
        import json
        import os
        import time as _time
        from gui.mods.offhangar2 import account_data
        acc = account_data.getAccount()

        def num(name, default=0):
            try:
                return int(getattr(acc, name, default) or 0)
            except Exception:
                return default


        data = {
            'credits': num('credits'),
            'gold': num('gold'),
            'bonds': num('crystal'),
            'freeXP': num('freeXP'),
            'lootboxes': num('lootBoxes', num('lootboxes', 0)),
            'lootboxTankChance': float(_num('LOOTBOX_TANK_CHANCE', 0.0)),
            'lootboxBookChance': float(_num('LOOTBOX_CREW_BOOK_CHANCE', 0.0)),
        }
        path = os.path.join(os.getcwd(), 'oh2_player_data.json')
        handle = open(path, 'w')
        try:
            handle.write(json.dumps(data, indent=2, sort_keys=True))
        finally:
            handle.close()
        _info('player data exported: credits=%s gold=%s bonds=%s freeXP=%s',
              data['credits'], data['gold'], data['bonds'], data['freeXP'])
        return True
    except Exception:
        _oops('exportPlayerData')
        return False


def _flag(name, default):
    return bool(_cfg(name, default))


def _oops(where):
    count = _EXC.get(where, 0) + 1
    _EXC[where] = count
    if count <= 3:
        try:
            log.exc('ai-fix stats: ' + where)
        except Exception:
            pass


def _isClass(owner):
    import types
    return isinstance(owner, (type, types.ClassType))


def _rawValue(owner, name):
    """原始描述符。类上可能是 staticmethod 对象，还原时必须原样放回。"""
    if _isClass(owner):
        return owner.__dict__.get(name)
    return getattr(owner, name, None)


def _current(owner, name):
    """可调用的原函数。staticmethod 要解包，否则调用时 TypeError。"""
    raw = _rawValue(owner, name)
    if isinstance(raw, staticmethod):
        return raw.__func__
    return raw


def _patch(owner, name, factory):
    original = _current(owner, name)
    if original is None or getattr(original, _TAG, False):
        return False
    replacement = factory(original)
    setattr(replacement, _TAG, True)
    _hooks.append((owner, name, _rawValue(owner, name), replacement))
    # 类是 staticmethod 才是普通函数（Python 2 否则变成 unbound method，
    # 调用时多要一个 self）；模块直接赋值即可。
    if _isClass(owner):
        setattr(owner, name, staticmethod(replacement))
    else:
        setattr(owner, name, replacement)
    return True


# ----------------------------------------------------------------------------
# 判断"这辆车是谁的、属于哪一类"
# ----------------------------------------------------------------------------

def _playerID():
    try:
        return getattr(BigWorld.player(), 'playerVehicleID', 0) or 0
    except Exception:
        return 0


def _isBot(vehicleID):
    """offhangar2 的 _teams 里有记录就是 bot。玩家不在里面。"""
    try:
        return int(vehicleID) in bots._teams
    except Exception:
        return False


def _classOf(descr):
    try:
        return bots._getVehicleClass(descr)
    except Exception:
        return 'medium'


def _multFor(vehicleID, descr, stat):
    """这辆车在某个属性上的倍率（1.0 = 原版）。

    stat 取 HP / DAMAGE / RELOAD / ARMOR / AMMO / SPEED / POWER / VISION / CAMO。
    """
    try:
        # 玩家优先。不能写成 `player and not _isBot()`：玩家车也会被
        # bots.registerTeam 登记进 _teams，那样判断永远为假，结果玩家一直
        # 拿 bot 的百分比（100%），倍率看起来"没生效"。
        if int(vehicleID) == _playerID():
            return _playerMult(stat)
        return _botMultFor(descr, stat)
    except Exception:
        _oops('multiler')
        return 1.0


# ---------------------------------------------------------------------------
# 单车倍率覆盖
#
# 配置里 AI_FIX_VEHICLE_RULES 是一行字符串，每条规则用 ;; 分隔，字段用 | 分：
#     <车辆名>|<伤害>|<装甲>|<装填>|<视野>|<隐蔽>
# 车辆名同时匹配 typeName（Ch05_T34_2）和本地化名（T-34-2），不分大小写，
# 先找完全相等，再找包含。空字段或 0 表示"这一项不覆盖"。
#
# 例： Ch05_T34_2|3|2|||;
# ---------------------------------------------------------------------------
_vRules = [None, None]
_vNames = [None, None]

_STAT_COLUMN = {'DAMAGE': 0, 'ARMOR': 1, 'RELOAD': 2, 'VISION': 3, 'CAMO': 4,
                'HP': 5, 'AMMO': 6, 'SPEED': 7, 'POWER': 8}
_RULE_FIELDS = 9


def _vehicleRules():
    try:
        raw = _cfg('AI_FIX_VEHICLE_RULES', '') or ''
    except Exception:
        raw = ''
    if not isinstance(raw, str):
        raw = str(raw)
    if _vRules[0] == raw:
        return _vRules[1]

    rules = []
    for chunk in raw.split(';;'):
        chunk = chunk.strip()
        if not chunk:
            continue
        parts = [p.strip() for p in chunk.split('|')]
        if len(parts) < 2:
            continue
        name = parts[0].lower()
        if not name:
            continue
        # 老格式只有 5 项，新格式 9 项；缺的按“不覆盖”处理
        values = [0.0] * _RULE_FIELDS
        for index in range(_RULE_FIELDS):
            pos = index + 1
            if pos >= len(parts):
                break
            text = parts[pos]
            try:
                values[index] = float(text) if text else 0.0
            except ValueError:
                values[index] = 0.0
        rules.append((name, values))

    _vRules[0] = raw
    _vRules[1] = rules
    return rules


def _playerVehicleNames():
    """玩家当前车的 typeName 和本地化名，都转小写。拿不到就返回空列表。"""
    try:
        player = BigWorld.player()
        vid = getattr(player, 'playerVehicleID', 0)
        if _vNames[0] == vid and _vNames[1] is not None:
            return _vNames[1]
        vehicle = player.getVehicleAttached()
        if vehicle is None:
            _vNames[0] = vid
            _vNames[1] = []
            return []

        names = []
        descr = getattr(vehicle, 'typeDescriptor', None)
        vtype = getattr(descr, 'type', None)
        for attr in ('typeName', 'userString'):
            value = getattr(vtype, attr, None)
            if value:
                names.append(str(value).lower())
        if not names:
            value = getattr(vehicle, 'publicInfo', None)
            if isinstance(value, dict):
                for key in ('vehicleTypeName', 'vehicleName'):
                    if value.get(key):
                        names.append(str(value[key]).lower())

        _vNames[0] = vid
        _vNames[1] = names
        return names
    except Exception:
        return []


def _vehicleMult(stat):
    """单车倍率。没有匹配的规则、或这一项是 0，都返回 1.0。"""
    column = _STAT_COLUMN.get(stat)
    if column is None:
        return 1.0

    rules = _vehicleRules()
    if not rules:
        return 1.0

    names = _playerVehicleNames()
    if not names:
        return 1.0

    hit = None
    for ruleName, values in rules:
        for candidate in names:
            if ruleName == candidate:
                hit = values
                break
        if hit is not None:
            break
    if hit is None:
        for ruleName, values in rules:
            for candidate in names:
                if ruleName in candidate:
                    hit = values
                    break
            if hit is not None:
                break
    if hit is None:
        return 1.0

    value = hit[column]
    return value if value > 0.0 else 1.0


def _playerMult(stat):
    value = _num('AI_FIX_PLAYER_%s_MULT' % stat, 1.0)
    if value <= 0.0:
        value = 1.0
    try:
        extra = _vehicleMult(stat)
        if extra != 1.0:
            value *= extra
    except Exception:
        _oops('vehicleMult ' + stat)
    return value


# 难度档位：0 简单 / 1 普通 / 2 困难 / 3 地狱
#   accuracy : 散布角倍率（>1 更不准，<1 更准）
#   misfire  : 这一发哑火的概率
_DIFFICULTY = {
    0: {'accuracy': 2.20, 'misfire': 0.35},
    1: {'accuracy': 1.00, 'misfire': 0.12},
    2: {'accuracy': 0.60, 'misfire': 0.03},
    3: {'accuracy': 0.35, 'misfire': 0.00},
}


def _difficulty():
    try:
        return int(_num('AI_FIX_BOT_DIFFICULTY', 1))
    except Exception:
        return 1


def _difficultyTable():
    return _DIFFICULTY.get(_difficulty(), _DIFFICULTY[1])


def _accuracyFactor():
    """散布角倍率：越大越打不准。"""
    try:
        # 允许用 0~10 的滑块微调，100 = 不动
        scale = _num('AI_FIX_DIFFICULTY_ACCURACY_PCT', 100.0) / 100.0
        if scale <= 0.0:
            scale = 1.0
        return _difficultyTable()['accuracy'] * scale
    except Exception:
        return 1.0


def _misfireChance():
    try:
        return max(0.0, min(0.9, _difficultyTable()['misfire']))
    except Exception:
        return 0.0


def _botMultFor(descr, stat):
    """按型号推 bot 类别，取该类别的百分比倍率。"""
    prefix = _CLASS_PREFIX.get(_classOf(descr))
    if prefix is None:
        return 1.0
    pct = _num('AI_FIX_BOT_%s_%s_PCT' % (prefix, stat), 100.0)
    if pct <= 0.0:
        return 1.0
    return pct / 100.0


_pendingIsPlayer = [False]
_maxHealthBase = {}


def _applyMaxHealth(descr, mult):
    """把 descr.maxHealth 设成 base * mult，base 取第一次见到的值。"""
    try:
        if descr is None:
            return
        key = id(descr)
        if key not in _maxHealthBase:
            _maxHealthBase[key] = int(getattr(descr, 'maxHealth', 0) or 0)
        base = _maxHealthBase[key]
        if base <= 0:
            return
        target = base if abs(mult - 1.0) <= 1e-9 else int(max(1, int(round(base * mult))))
        # VehicleDescr.maxHealth 是只读派生属性，写不进去就放弃（血量倍率已从 UI 移除）
        try:
            descr.maxHealth = target
        except Exception:
            pass
    except Exception:
        _oops('applyMaxHealth')


_hpLog = [0]
_hpTrace = [0]


def _wrapSpawnPlayerVehicle(original):
    """玩家车：打上标记，让 _entityState 知道该套玩家倍率。"""
    def _spawnPlayerVehicle(*args, **kwargs):
        _pendingIsPlayer[0] = True
        try:
            return original(*args, **kwargs)
        finally:
            _pendingIsPlayer[0] = False
    return _spawnPlayerVehicle


def _wrapEntityState(original):
    def _entityState(*args, **kwargs):
        state = original(*args, **kwargs)
        try:
            descr = args[1] if len(args) > 1 else kwargs.get('descr')
            # descr.maxHealth 是只读的（C 扩展属性），只能改 state 里的值
            if _pendingIsPlayer[0]:
                mult = _playerMult('HP')
                who = 'player'
            else:
                mult = _botMultFor(descr, 'HP')
                who = 'bot'
            if abs(mult - 1.0) > 1e-9:
                base = float(state.get('health') or 0.0)
                if base > 0.0:
                    new = int(max(1, int(round(base * mult))))
                    state['health'] = new
                    if _hpTrace[0] < 8:
                        _hpTrace[0] += 1
                        _info('HP %s %s: health %d -> %d (x%.2f)',
                              who, getattr(descr, 'name', '?'), int(base), new, mult)
        except Exception:
            _oops('entityState')
        return state
    return _entityState


def _wrapArenaVehInfo(original):
    # *args/**kwargs 必须透传：调用方会带 prebattleID 等参数，写死形参就
    # 会在每辆车创建时报 TypeError，整场空图（踩过一次）。
    def _arenaVehInfo(*args, **kwargs):
        info = original(*args, **kwargs)
        try:
            vehID = args[0] if len(args) > 0 else kwargs.get('vehID', 0)
            descr = args[1] if len(args) > 1 else kwargs.get('descr')
            mult = _multFor(vehID, descr, 'HP')
            if abs(mult - 1.0) > 1e-9:
                base = float(info.get('maxHealth') or 0.0)
                if base > 0.0:
                    info['maxHealth'] = int(max(1, int(round(base * mult))))
        except Exception:
            _oops('arenaVehInfo')
        return info
    return _arenaVehInfo


_dmgLog = [0]


def _wrapApplyDamage(original):
    def _applyDamage(*args, **kwargs):
        try:
            targetID = args[0] if len(args) > 0 else kwargs.get('targetID')
            attackerID = args[1] if len(args) > 1 else kwargs.get('attackerID')
            damage = args[2] if len(args) > 2 else kwargs.get('damage')
            descr = None
            try:
                attacker = BigWorld.entity(attackerID)
                descr = getattr(attacker, 'typeDescriptor', None)
            except Exception:
                descr = None
            mult = 1.0
            if descr is not None and damage:
                mult = _multFor(attackerID, descr, 'DAMAGE')
                if abs(mult - 1.0) > 1e-9:
                    damage = damage * mult
                    if len(args) > 2:
                        args = list(args)
                        args[2] = damage
                        args = tuple(args)
                    else:
                        kwargs['damage'] = damage
            # 前 8 次伤害记一行，够判断倍率到底走没走到
            if _dmgLog[0] < 8:
                _dmgLog[0] += 1
                _info('damage #%d: attacker=%s target=%s dmg=%s descr=%s mult=%.2f',
                      _dmgLog[0], attackerID, targetID, damage,
                      getattr(descr, 'name', None), mult)
        except Exception:
            _oops('applyDamage')
        return original(*args, **kwargs)
    return _applyDamage


# ----------------------------------------------------------------------------
# 装填：玩家走 _gunCycle，bot 走 botGunCycle
# 两者都返回 {'reloadTime':..., 'reloadTimes':...}
# ----------------------------------------------------------------------------

def _scaleCycle(cycle, mult):
    if not cycle or abs(mult - 1.0) <= 1e-9:
        return cycle
    try:
        if 'reloadTime' in cycle:
            cycle['reloadTime'] = max(0.1, float(cycle['reloadTime']) * mult)
        times = cycle.get('reloadTimes')
        if times:
            cycle['reloadTimes'] = tuple(max(0.1, float(t) * mult) for t in times)
    except Exception:
        _oops('scaleCycle')
    return cycle


def _wrapGunCycle(original):
    def _gunCycle(*args, **kwargs):
        cycle = original(*args, **kwargs)
        descriptor = args[0] if len(args) > 0 else kwargs.get('descriptor')
        forPlayer = args[1] if len(args) > 1 else kwargs.get('forPlayer', True)
        try:
            if forPlayer:
                mult = _playerMult('RELOAD')
            else:
                prefix = _CLASS_PREFIX.get(_classOf(descriptor))
                if prefix is None:
                    return cycle
                pct = _num('AI_FIX_BOT_%s_RELOAD_PCT' % prefix, 100.0)
                mult = pct / 100.0 if pct > 0.0 else 1.0
            _scaleCycle(cycle, mult)
        except Exception:
            _oops('gunCycle')
        return cycle
    return _gunCycle


def _wrapBotGunCycle(original):
    def _botGunCycle(*args, **kwargs):
        cycle = original(*args, **kwargs)
        descriptor = args[0] if len(args) > 0 else kwargs.get('descriptor')
        try:
            prefix = _CLASS_PREFIX.get(_classOf(descriptor))
            if prefix is not None:
                pct = _num('AI_FIX_BOT_%s_RELOAD_PCT' % prefix, 100.0)
                _scaleCycle(cycle, pct / 100.0 if pct > 0.0 else 1.0)
        except Exception:
            _oops('botGunCycle')
        return cycle
    return _botGunCycle


# ----------------------------------------------------------------------------
# 装甲：armour.resolve 结算穿透时把目标装甲乘上倍率
# ----------------------------------------------------------------------------

def _wrapArmourResolve(original):
    def _resolve(*args, **kwargs):
        try:
            target = args[0] if len(args) > 0 else kwargs.get('target')
            vehicleID = getattr(target, 'id', 0)
            descr = getattr(target, 'typeDescriptor', None)
            mult = _multFor(vehicleID, descr, 'ARMOR')
            if mult and abs(mult - 1.0) > 1e-9:
                # 装甲倍率 > 1 相当于更难穿透，乘在穿透力上是倒数
                factor = 1.0 / mult
                if len(args) >= 7:
                    args = list(args)
                    args[6] = float(args[6]) * factor
                    args = tuple(args)
                else:
                    base = kwargs.get('piercingMultiplier', 1.0)
                    kwargs['piercingMultiplier'] = float(base) * factor
        except Exception:
            _oops('armourResolve')
        return original(*args, **kwargs)
    return _resolve


# ----------------------------------------------------------------------------
# 占家速度
#
# 速率写死在 capture._tick 的循环里（rate = 车数 * dt），没有配置项。
# 与其把那一百多行复制过来改一个乘号，不如原样跑一遍、再补差额：
# 原逻辑照常推进，我们只把"这次涨了多少"按倍率补上剩下的部分。
# 这样占领状态机、提示、结算全都不动，只有速度变了。
# ----------------------------------------------------------------------------

def _wrapCaptureTick(original):
    def _tick(*args, **kwargs):
        mult = _num('AI_FIX_CAPTURE_RATE', 1.0)
        before = None
        if abs(mult - 1.0) > 1e-9:
            try:
                from gui.mods.offhangar2 import capture
                before = {}
                for key, base in capture._bases.items():
                    before[key] = (float(base.get('points') or 0.0),
                                   len(base.get('invaders') or {}))
            except Exception:
                before = None
                _oops('captureTick.before')

        result = original(*args, **kwargs)

        if before:
            try:
                from gui.mods.offhangar2 import capture
                for key, base in capture._bases.items():
                    prev, invaders = before.get(key, (0.0, 0))
                    if invaders <= 0 or base.get('isCaptured'):
                        continue
                    now_points = float(base.get('points') or 0.0)
                    delta = now_points - prev
                    if delta > 0.0:
                        extra = delta * (mult - 1.0)
                        base['points'] = min(100.0, now_points + extra)
            except Exception:
                _oops('captureTick.after')
        return result
    return _tick


# ----------------------------------------------------------------------------
# bot 主动占家
#
# 原版只在"存活敌人 <= 3"时、让一半的车去敌方基地（bots._Wanderer._pick
# 开头那段）。敌人多于 3 台时没有任何占家行为，所以很多局根本看不到占家。
#
# 这里在 _pick 之后做一次覆盖：条件满足就把它送去敌方基地。阈值可配，
# 也可以整个关掉。只在没有交战目标时才接管，正在开火的车不动。
# ----------------------------------------------------------------------------

def _takeBaseEnabled():
    return bool(_cfg('AI_FIX_BOTS_TAKE_BASE', True))


def _takeBaseThreshold():
    value = _num('AI_FIX_BOTS_TAKE_BASE_AT', 5.0)
    if value < 1.0:
        value = 1.0
    return int(value)


def _aliveEnemyCount(team):
    try:
        count = 0
        for vehicleID, vehicle in bots._entities():
            if bots.teamOf(vehicleID) == team:
                continue
            if getattr(vehicle, 'isStarted', False) and bots._isAlive(vehicle):
                count += 1
        return count
    except Exception:
        _oops('aliveEnemies')
        return 999


def _defendEnabled():
    try:
        return bool(int(_num('AI_FIX_DEFEND_BASE', 1)))
    except Exception:
        return True


def _ourBaseUnderAttack(team):
    """己方基地正在被占时返回 (x, z)，否则 None。"""
    try:
        if not team:
            return None
        from gui.mods.offhangar2 import capture
        for baseKey, base in getattr(capture, '_bases', {}).items():
            if base.get('baseTeam') != int(team):
                continue
            if base.get('isCaptured'):
                continue
            try:
                points = float(base.get('points') or 0.0)
            except (TypeError, ValueError):
                points = 0.0
            # 只要对方已经攒起来进度就回去，不必等快占满
            if points > 0.5:
                return (base.get('posX', 0.0), base.get('posZ', 0.0))
    except Exception:
        _oops('ourBaseUnderAttack')
    return None


def _wrapBotPick(original):
    def _pick(self, state, now):
        result = original(self, state, now)
        try:
            # 自家基地被踩了：不管在干什么，先回去
            if _defendEnabled():
                basePos = _ourBaseUnderAttack(int(getattr(self, 'team', 0) or 0))
                if basePos is not None:
                    import Math
                    self.target = Vector3(basePos[0], state.position.y, basePos[1])
                    self.holdPosition = False
                    self.deadline = now + 30.0
                    return result
        except Exception:
            _oops('botPick.defend')
        try:
            if not _takeBaseEnabled():
                return result
            # 正在打就不动它
            if getattr(self, 'enemy', None) is not None:
                return result
            # 火炮不占家（原版也是这么分的：它靠射程，不靠推进）
            if str(getattr(self, 'vehClass', '')) == 'spg':
                return result
            # 一半的车去就够，全去会没人防守
            try:
                if int(getattr(self, 'botIndex', 0)) % 2 != 0:
                    return result
            except Exception:
                pass
            if _aliveEnemyCount(getattr(self, 'team', 0)) > _takeBaseThreshold():
                return result

            from gui.mods.offhangar2 import capture
            base = capture.getEnemyBasePosition(getattr(self, 'team', 0))
            if base is None:
                return result

            import Math
            self.target = Vector3(base.x, state.position.y, base.z)
            self.holdPosition = False
            self.deadline = now + 25.0
        except Exception:
            _oops('botPick.takeBase')
        return result
    return _pick


# ----------------------------------------------------------------------------

# ----------------------------------------------------------------------------
# 视野 / 隐蔽
#
# spotting._dataFor(vehicle) 是这两个值的唯一计算点，结果按车辆缓存在
# _vehData 里。包装它，乘完倍率再返回，后面所有发现判定都跟着变。
# ----------------------------------------------------------------------------

# 谁正在开火：_scatterVelocity 只拿得到角度，靠这个上下文判断是不是 bot
_firingVehicle = [None]


def _wrapScatterVelocity(original):
    def _scatterVelocity(velocity, dispersionAngle):
        try:
            vehicle = _firingVehicle[0]
            if vehicle is not None and _isBot(getattr(vehicle, 'id', None)) and dispersionAngle > 0.0:
                dispersionAngle *= _accuracyFactor()
        except Exception:
            _oops('scatter.difficulty')
        return original(velocity, dispersionAngle)

    return _scatterVelocity


def _wrapFireShell(original):
    def _fireShell(avatar, vehicle, descriptor, *args, **kwargs):
        previous = _firingVehicle[0]
        _firingVehicle[0] = vehicle
        try:
            # 哑火：低难度下这一发干脆不放，假装还在瞄
            try:
                chance = _misfireChance()
                if chance > 0.0 and not _isPlayerVehicle(vehicle) and _isBot(getattr(vehicle, 'id', None)):
                    import random as _random
                    if _random.random() < chance:
                        return False
            except Exception:
                _oops('fireShell.misfire')
            return original(avatar, vehicle, descriptor, *args, **kwargs)
        finally:
            _firingVehicle[0] = previous

    return _fireShell


def _wrapDataFor(original):
    def _dataFor(*args, **kwargs):
        data = original(*args, **kwargs)
        vehicle = args[0] if len(args) > 0 else kwargs.get('vehicle')
        if not data:
            return data
        try:
            descr = getattr(vehicle, 'typeDescriptor', None)
            vehicleID = getattr(vehicle, 'id', 0)

            vision = _multFor(vehicleID, descr, 'VISION')
            if abs(vision - 1.0) > 1e-9 and data.get('viewRange'):
                data['viewRange'] = float(data['viewRange']) * vision

            camo = _multFor(vehicleID, descr, 'CAMO')
            if abs(camo - 1.0) > 1e-9:
                for key in ('camoMoving', 'camoStill'):
                    if data.get(key):
                        data[key] = float(data[key]) * camo
        except Exception:
            _oops('dataFor')
        return data
    return _dataFor


# ----------------------------------------------------------------------------
# 极速 / 马力
#
# drive.start 会给每辆车建一个 state，里面是 fwdLimit / bkwdLimit /
# enginePower（都从 descriptor.physics 读来）。车一生成就按倍率改掉，
# 后面的物理积分自然按新值跑。
# ----------------------------------------------------------------------------

def _wrapDriveStart(original):
    def _driveStart(*args, **kwargs):
        result = original(*args, **kwargs)
        vehicle = args[0] if len(args) > 0 else kwargs.get('vehicle')
        try:
            state = None
            try:
                from gui.mods.offhangar2 import drive
                state = drive._states.get(getattr(vehicle, 'id', 0))
            except Exception:
                state = None
            if state is None:
                return result

            descr = getattr(vehicle, 'typeDescriptor', None)
            vehicleID = getattr(vehicle, 'id', 0)
            speed = _multFor(vehicleID, descr, 'SPEED')
            power = _multFor(vehicleID, descr, 'POWER')

            # 物理不读 fwdLimit（那只是初始化时记的一个数）。WG 的简单物理是
            #     v = P / m / 12.2625 / rollingFriction
            # 所以马力动 smplPower，极速动 rollingFriction。
            data = getattr(state, 'wgData', None)
            if isinstance(data, dict):
                if abs(power - 1.0) > 1e-9 and data.get('smplPower'):
                    data['smplPower'] = float(data['smplPower']) * power
                if abs(speed - 1.0) > 1e-9:
                    rf = data.get('rollingFriction')
                    if rf:
                        try:
                            data['rollingFriction'] = tuple(
                                (float(x) / speed) if x else x for x in rf)
                        except Exception:
                            pass
            # fwdLimit 也翻一下：有 clamp 的地方会用到，没有也无害
            if abs(speed - 1.0) > 1e-9:
                try:
                    drive.stopVehicle(int(vid))
                except Exception:
                    pass
                try:
                    drive.stopVehicle(int(vid))
                except Exception:
                    pass
                if getattr(state, 'fwdLimit', None):
                    state.fwdLimit = float(state.fwdLimit) * speed
                if getattr(state, 'bkwdLimit', None):
                    state.bkwdLimit = float(state.bkwdLimit) * speed
            if abs(power - 1.0) > 1e-9 and getattr(state, 'enginePower', None):
                state.enginePower = float(state.enginePower) * power


            if _hpLog[0] < 16:
                _hpLog[0] += 1
                _info('drive %s: speed x%.2f power x%.2f -> fwd=%.2f smplPower=%s friction=%s',
                      getattr(descr, 'name', '?'), speed, power,
                      float(getattr(state, 'fwdLimit', 0.0)),
                      data.get('smplPower') if isinstance(data, dict) else '?',
                      data.get('rollingFriction') if isinstance(data, dict) else '?')
        except Exception:
            _oops('driveStart')
        return result
    return _driveStart


_ammoDoubled = set()


def _isPlayerShell(vehicleID, compactDescr):
    """是不是玩家车上的一门炮弹条目。"""
    try:
        if int(vehicleID) != _playerID():
            return False
        from items import ITEM_TYPES, vehicles
        return vehicles.parseIntCompactDescr(abs(compactDescr))[0] == ITEM_TYPES.shell
    except Exception:
        return False


def _wrapUpdateVehicleAmmo(original):
    """把玩家携带的每种炮弹数量乘上倍率。

    思路来自 [YK]战场两倍弹药：真正决定"车里有多少发"的是
    Avatar.PlayerAvatar.updateVehicleAmmo，不是 descr.gun.maxAmmo。
    每种炮弹每局只乘一次，避免每帧翻倍。
    """
    def _updateVehicleAmmo(self, vehicleID, compactDescr, count, *args, **kwargs):
        try:
            if _isPlayerShell(vehicleID, compactDescr) and count and count > 0:
                key = (int(vehicleID), abs(int(compactDescr)))
                if key not in _ammoDoubled:
                    _ammoDoubled.add(key)
                    mult = _playerMult('AMMO')
                    if abs(mult - 1.0) > 1e-9:
                        newCount = int(round(float(count) * mult))
                        if newCount > 0:
                            _info('ammo: shell %s %d -> %d (x%.2f)',
                                  compactDescr, int(count), newCount, mult)
                            count = newCount
        except Exception:
            _oops('updateVehicleAmmo')
        return original(self, vehicleID, compactDescr, count, *args, **kwargs)
    return _updateVehicleAmmo


def _wrapShellsValidForGun(original):
    """允许存档里的弹药配置超过原版容量（否则每局都被重置回默认分配）。"""
    def _shellsValidForGun(*args, **kwargs):
        try:
            mult = _playerMult('AMMO')
            if abs(mult - 1.0) > 1e-9:
                flat = args[0] if len(args) > 0 else kwargs.get('flat')
                descr = args[1] if len(args) > 1 else kwargs.get('descr')
                if flat and descr is not None:
                    from gui.mods.offhangar2 import loadout
                    allowed = set(shot.shell.compactDescr for shot in descr.gun.shots)
                    total = 0
                    for compactDescr, count in loadout.unpackPairs(flat):
                        if abs(compactDescr) not in allowed or count < 0:
                            return False
                        total += count
                    limit = int(float(descr.gun.maxAmmo) * mult)
                    if total <= limit:
                        return True
        except Exception:
            _oops('shellsValidForGun')
        return original(*args, **kwargs)
    return _shellsValidForGun


def _applyAmmo(descr, vehicleID):
    try:
        gun = getattr(descr, 'gun', None)
        if gun is None:
            return
        key = id(descr)
        if key not in _ammoOriginal:
            _ammoOriginal[key] = int(getattr(gun, 'maxAmmo', 0) or 0)
        base = _ammoOriginal[key]
        if base <= 0:
            return
        mult = _multFor(vehicleID, descr, 'AMMO')
        target = base if abs(mult - 1.0) <= 1e-9 else int(max(1, int(round(base * mult))))
        # VehicleDescr.maxHealth 是只读派生属性，写不进去就放弃（血量倍率已从 UI 移除）
        try:
            descr.maxHealth = target
        except Exception:
            pass
    except Exception:
        _oops('applyAmmo')

# ----------------------------------------------------------------------------
# 坦克类别组成
#
# spawnAll 里每个 bot 被标成 light / spg / other 三种角色，other 由内部的
# _classRotor 自己摊成中/重/反。所以原版没法指定"我要 4 台中坦"。
#
# 但 _pickTankForSlot 的 role 参数是直接当 tier_data 的键用的，而 tier_data
# 的键就是 WG 的 tags：lightTank / mediumTank / heavyTank / AT-SPG / spg。
# 也就是说它本来就支持五类，只是没人这样调过。
#
# 做法：每次 spawn 一辆车之前，按配置的配额算出这辆该是什么类，存进
# _compoWant；_pickTankForSlot 的包装看到它就用它顶掉原来的 role。
# ----------------------------------------------------------------------------

_COMPO_TAGS = ('lightTank', 'mediumTank', 'heavyTank', 'AT-SPG', 'SPG')
_compoWant = [None]
_compoCounts = {}


def _compositionFor(team):
    """读某队的配比，返回 5 个整数或 None。"""
    try:
        key = 'BOTS_TEAM1_COMPOSITION' if int(team) == 1 else 'BOTS_TEAM2_COMPOSITION'
        raw = str(_cfg(key, '') or '').strip()
        if not raw:
            return None
        parts = [p for p in raw.replace(';', ',').replace('/', ',').replace(' ', ',').split(',') if p]
        if len(parts) != 5:
            return None
        values = []
        for part in parts:
            try:
                n = int(float(part))
            except (TypeError, ValueError):
                return None
            values.append(max(0, min(15, n)))
        if sum(values) <= 0:
            return None
        return values
    except Exception:
        _oops('composition')
        return None


def _nextClassFor(team):
    """这一辆该是什么类。配额用完了就返回 None，交回原版逻辑。"""
    targets = _compositionFor(team)
    if targets is None:
        return None
    got = _compoCounts.setdefault(int(team), {})
    for index, target in enumerate(targets):
        if got.get(index, 0) < target:
            got[index] = got.get(index, 0) + 1
            return _COMPO_TAGS[index]
    return None


_compoUsed = {}


def _descrTags(descr):
    """车辆描述符上的类别标签。"""
    try:
        tags = getattr(getattr(descr, 'type', None), 'tags', None)
        if tags:
            return tags
        return getattr(descr, 'tags', None) or ()
    except Exception:
        return ()


def _descrLevel(descr):
    try:
        return int(getattr(descr, 'level', 0) or 0)
    except Exception:
        return 0


def _pickByCompoTag(tag, tier=None):
    """按类别挑车，并保持原来的等级。

    原版 _pickTankForSlot 严格留在被要求的 tier 上；这里如果乱挑，
    就会出现 XI 级和 III 级混编的队伍。
    """
    try:
        pool = getattr(bots, '_tankPool', None)
        if not pool:
            return None

        sameTag = [(cd, d) for cd, d in pool if tag in _descrTags(d)]
        if not sameTag:
            return None

        used = _compoUsed.setdefault(tag, set())

        if tier:
            # 1. 同级同类，还没用过
            for cd, d in sameTag:
                if _descrLevel(d) == tier and cd not in used:
                    used.add(cd)
                    return ({'compDescr': cd}, d)
            # 2. 同级同类，用过了（重复也比跨级好）
            for cd, d in sameTag:
                if _descrLevel(d) == tier:
                    return ({'compDescr': cd}, d)
            # 3. 相邻 +/-1，再 +/-2（和队伍等级差一致）
            for delta in (1, 2):
                for cd, d in sameTag:
                    if abs(_descrLevel(d) - tier) == delta:
                        used.add(cd)
                        return ({'compDescr': cd}, d)

        # 4. 兜底：同类别任意一辆
        for cd, d in sameTag:
            if cd not in used:
                used.add(cd)
                return ({'compDescr': cd}, d)
        return ({'compDescr': sameTag[0][0]}, sameTag[0][1])
    except Exception:
        _oops('pickByCompoTag')
        return None


def _wrapGetBotTank(original):
    """_getBotTank(index) 是 _spawnOne 真正调用的选车入口。"""

    def _getBotTank(index):
        want = _compoWant[0]
        if want:
            picked = _pickByCompoTag(want)
            if picked is not None:
                return picked
        return original(index)

    return _getBotTank


def _wrapSpawnOne(original):
    def _spawnOne(*args, **kwargs):
        # 新的一局：配额和已用车辆都要清零，否则第二局配额早就耗尽，
        # _nextClassFor 返回 None，配比就静默失效了。
        try:
            arena = args[1] if len(args) > 1 else kwargs.get('arena')
            if arena is not _lastArena[0]:
                _lastArena[0] = arena
                _compoCounts.clear()
                _compoUsed.clear()
                _diagCompoMiss[0] = 0
                _battleTierPair[0] = _chooseTierPair()
                _info('new battle: composition counters reset, tier pair %s',
                      _battleTierPair[0])
        except Exception:
            _oops('spawnOne.reset')

        # spawnAll 已经按原版逻辑把车选好，放在 assigned_descr 里。
        # 这里按配比把车卡换成对应类别的那一辆。
        try:
            team = args[3] if len(args) > 3 else kwargs.get('team')
            want = _nextClassFor(team)
            if want:
                # 用车卡自带的等级，保证换车不跨级
                src = args[8] if len(args) > 8 else kwargs.get('assigned_descr')
                tier = _descrLevel(src) if src is not None else None
                picked = _pickByCompoTag(want, tier)
                if picked is None:
                    try:
                        if _diagCompoMiss[0] < 6:
                            _diagCompoMiss[0] += 1
                            _info('compo miss: want=%s tier=%s pool=%s', want, tier, len(getattr(bots, '_tankPool', []) or []))
                    except Exception:
                        pass
                if picked is not None:
                    descr = picked[1]
                    if descr is not None:
                        if len(args) > 8:
                            args = tuple(list(args[:8]) + [descr] + list(args[9:]))
                        else:
                            kwargs['assigned_descr'] = descr
        except Exception:
            _oops('spawnOne.compo')

        # bot 血量：按类别改 descr.maxHealth
        try:
            descr = args[8] if len(args) > 8 else kwargs.get('assigned_descr')
            if descr is None:
                descr = args[1] if len(args) > 1 else kwargs.get('descr')
            if descr is not None:
                _applyMaxHealth(descr, _botMultFor(descr, 'HP'))
        except Exception:
            _oops('spawnOne.hp')

        return original(*args, **kwargs)

    return _spawnOne


_battleTierPair = [None]
_lastArena = [None]
_diagCompoMiss = [0]


def _parseTierPair(part):
    try:
        a, b = part.split(':')
        a, b = int(a), int(b)
    except (ValueError, AttributeError):
        return None
    if a > b:
        a, b = b, a
    a = max(-2, min(2, a))
    b = max(-2, min(2, b))
    return (a, b)


def _tierPairs():
    """配置里选中的等级组合，空列表表示随机（原版分房）。"""
    try:
        raw = str(_cfg('AI_FIX_TIER_PAIRS', '') or '').strip()
        if not raw:
            return []
        pairs = []
        for part in raw.split(','):
            part = part.strip()
            if not part:
                continue
            pair = _parseTierPair(part)
            if pair is not None:
                pairs.append(pair)
        return pairs
    except Exception:
        return []


def _chooseTierPair():
    """每局挑一个组合，没有就用 None。"""
    try:
        pairs = _tierPairs()
        if not pairs:
            return None
        import random as _random
        return _random.choice(pairs)
    except Exception:
        return None


def _tierFromPair(pair):
    """按组合挑一个具体等级（高等级占少数，和原版 3:12 的比例接近）。"""
    try:
        playerTier = _playerTierSafe()
        if not playerTier:
            return None
        low = max(1, min(11, playerTier + pair[0]))
        high = max(1, min(11, playerTier + pair[1]))
        if low == high:
            return low
        import random as _random
        return high if _random.random() < 0.3 else low
    except Exception:
        return None


def _playerTierSafe():
    try:
        return int(bots._playerTier())
    except Exception:
        return 0


def _pickInTierRange(low, high, tag=None):
    """在 [low, high] 里挑一辆，优先没used过；tag 为 None 时任何类别都行。"""
    try:
        pool = getattr(bots, '_tankPool', None)
        if not pool:
            return None
        key = tag or '_any'
        used = _compoUsed.setdefault(key, set())
        fallback = None
        for cd, d in pool:
            level = _descrLevel(d)
            if level < low or level > high:
                continue
            if tag is not None and tag not in _descrTags(d):
                continue
            entry = ({'compDescr': cd}, d)
            if cd not in used:
                used.add(cd)
                return entry
            if fallback is None:
                fallback = entry
        return fallback
    except Exception:
        _oops('pickInTierRange')
        return None


def _tierOffset():
    """队伍等级相对玩家等级的偏移，-2 ~ +2。"""
    try:
        value = int(_num('AI_FIX_TIER_OFFSET', 0))
    except Exception:
        return 0
    return max(-2, min(2, value))


def _applyTierOffset(tier):
    """把原版算出来的 tier 平移到目标等级，夹在 1..11。"""
    try:
        base = int(tier or 0)
    except (TypeError, ValueError):
        return tier
    offset = _tierOffset()
    if not offset:
        return base
    return max(1, min(11, base + offset))


def _wrapPickTankForSlot(original):
    def _pickTankForSlot(*args, **kwargs):
        # 等级：优先用本局抽到的组合，其次旧的整体偏移
        requested = None
        try:
            pair = _battleTierPair[0]
            if pair is not None:
                requested = _tierFromPair(pair)
            if requested is None:
                if len(args) > 0:
                    requested = _applyTierOffset(args[0])
                elif 'tier' in kwargs:
                    requested = _applyTierOffset(kwargs.get('tier'))
            if requested is not None:
                if len(args) > 0:
                    shifted = list(args)
                    shifted[0] = requested
                    args = tuple(shifted)
                elif 'tier' in kwargs:
                    kwargs['tier'] = requested
        except Exception:
            _oops('pickTank.tier')

        result = None
        want = _compoWant[0]
        if want:
            try:
                if len(args) > 1:
                    patched = list(args)
                    patched[1] = want
                    result = original(*patched, **kwargs)
                elif 'role' in kwargs:
                    kwargs2 = dict(kwargs)
                    kwargs2['role'] = want
                    result = original(*args, **kwargs2)
            except Exception:
                _oops('pickTank.compo')

        if result is None:
            result = original(*args, **kwargs)

        # 闸门：结果必须贴近请求的 tier。
        # 原版在某一级找不到车会跳到很远（实测 8 级跳到 6 甚至 5），
        # 那就是一场战斗跨五级的来源。
        try:
            playerTier = _playerTierSafe()
            descr = result[1] if result else None
            level = _descrLevel(descr) if descr is not None else 0
            if requested and playerTier and level and level != requested:
                low, high = max(1, playerTier - 2), min(11, playerTier + 2)
                # 依次尝试：请求级 -> 相邻一级 -> 保持原结果
                for candidate in (requested, requested - 1, requested + 1):
                    if candidate < low or candidate > high:
                        continue
                    replacement = _pickInTierRange(candidate, candidate, want)
                    if replacement is not None:
                        return replacement
        except Exception:
            _oops('pickTank.tierGate')

        return result
    return _pickTankForSlot


def _wrapSpawnAll(original):
    def _spawnAll(*args, **kwargs):
        _compoCounts.clear()
        _compoUsed.clear()
        try:
            _battleTierPair[0] = _chooseTierPair()
            if _battleTierPair[0] is not None:
                _info('tier pair this battle: %s (player tier %s)',
                      _battleTierPair[0], _playerTierSafe())
        except Exception:
            _battleTierPair[0] = None
        try:
            _info('composition: team1=%s team2=%s', _compositionFor(1), _compositionFor(2))
        except Exception:
            pass
        return original(*args, **kwargs)
    return _spawnAll

# install / uninstall
# ----------------------------------------------------------------------------

def install():
    if _installed[0]:
        return True
    try:
        from gui.mods.offhangar2 import spawn, shooting, armour, fake_server

        done = []
        if _patch(spawn, 'entityState', _wrapEntityState):
            done.append('health.init')
        if _patch(spawn, '_arenaVehInfo', _wrapArenaVehInfo):
            done.append('health.panel')
        if _patch(spawn, 'spawnPlayerVehicle', _wrapSpawnPlayerVehicle):
            done.append('health.player')
        if _patch(shooting, 'applyDamage', _wrapApplyDamage):
            done.append('damage')
        if _patch(shooting, '_gunCycle', _wrapGunCycle):
            done.append('reload.player')
        if _patch(shooting, 'botGunCycle', _wrapBotGunCycle):
            done.append('reload.bot')
        if _patch(armour, 'resolve', _wrapArmourResolve):
            done.append('armour')

        # 弹药倍率：已停用。
        # 曾用 [YK] 的 updateVehicleAmmo 方案，但配套的 shellsValidForGun
        # 包装把存档配置判成无效，导致整辆车 0 弹药（supplied 0 shell
        # types / none in the rack）。宁可没有这个功能，也不能让玩家上
        # 战场没弹。恢复原版弹药。
        # 想再试的话：打开 AI_FIX_AMMO_PATCH，并先确认 shellsValidForGun
        # 的 limit 计算不会低于存档里已有的总弹数。
        if _flag('AI_FIX_AMMO_PATCH', False):
            try:
                import Avatar
                if _patch(Avatar.PlayerAvatar, 'updateVehicleAmmo', _wrapUpdateVehicleAmmo):
                    done.append('ammo.patch')
            except Exception:
                _oops('install ammo')
            try:
                from gui.mods.offhangar2 import loadout
                if _patch(loadout, 'shellsValidForGun', _wrapShellsValidForGun):
                    done.append('ammo.loadout')
            except Exception:
                _oops('install loadout')

        try:
            from gui.mods.offhangar2 import capture
            if _patch(capture, '_tick', _wrapCaptureTick):
                done.append('capture.rate')
        except Exception:
            _oops('install capture')

        try:
            if _patch(bots._Wanderer, '_pick', _wrapBotPick):
                done.append('capture.bots')
        except Exception:
            _oops('install takeBase')

        try:
            from gui.mods.offhangar2 import spotting
            if _patch(spotting, '_dataFor', _wrapDataFor):
                done.append('vision+camo')
        except Exception:
            _oops('install spotting')

        try:
            from gui.mods.offhangar2 import drive
            if _patch(drive, 'start', _wrapDriveStart):
                done.append('speed+power+ammo')
        except Exception:
            _oops('install drive')

        # 结算系数（伤害/击杀 -> 银币/经验）
        try:
            from gui.mods.offhangar2 import results as _results
            if _patch(_results, '_economy', _wrapEconomy):
                done.append('economy')
        except Exception:
            _oops('install economy')

        # 一键杀敌（F9）
        try:
            try:
                from Avatar import PlayerAvatar as _PA
                if _patch(_PA, 'handleKey', _wrapHandleKey):
                    done.append('killAllKey')
            except Exception:
                _oops('killAll.target')
        except Exception:
            _oops('install killAll')


        # 战斗记录
        try:
            from gui.mods.offhangar2 import results
            if _patch(results, 'postBattleResults', _wrapPostBattleResults):
                done.append('battleLog')
        except Exception:
            _oops('install battleLog')

        # 难度：射击精度 + 开火频率
        try:
            from gui.mods.offhangar2 import shooting
            if _patch(shooting, '_scatterVelocity', _wrapScatterVelocity):
                done.append('difficulty.accuracy')
            if _patch(shooting, '_fireShell', _wrapFireShell):
                done.append('difficulty.firerate')
        except Exception:
            _oops('install difficulty')

        # 坦克类别组成：三个钩子要一起挂，缺一个就整组退回原版
        try:
            spawn_ok = _patch(bots, '_spawnOne', _wrapSpawnOne)
            pick_ok = _patch(bots, '_pickTankForSlot', _wrapPickTankForSlot)
            tank_ok = _patch(bots, '_getBotTank', _wrapGetBotTank)
            reset_ok = _patch(bots, 'spawnAll', _wrapSpawnAll)
            if spawn_ok and tank_ok:
                done.append('composition')
            if reset_ok:
                done.append('composition.reset')

        except Exception:
            _oops('install composition')


        # 自检：这些助手缺一个，对应的倍率就会静默失效。
        # 之前几次"改了没反应"全是它们被误删导致的，打出来省得再猜。
        try:
            missing = [n for n in ('_playerMult', '_botMultFor', '_applyMaxHealth', '_dmgLog', '_scaleCycle', '_nextClassFor', '_compositionFor')
                       if n not in globals()]
            _info('self-check: %s', 'all helpers present' if not missing else ('MISSING ' + ', '.join(missing)))
        except Exception:
            _oops('selfcheck')
        # 每局结束给债券/金币（配置为 0 时内部直接返回）
        try:
            from gui.mods.offhangar2 import battle as _battle
            if _patch(_battle, 'leave', _wrapBattleLeave):
                done.append('reward.perBattle')
            if _patch(_battle, 'enter', _wrapBattleEnter):
                done.append('override.onBattle')
        except Exception:
            _oops('install reward')

        # 先套用启动器暂存的改值，再导出当前值给启动器显示
        try:
            applyPlayerDataOverride()
        except Exception:
            _oops('install override')
        try:
            exportPlayerData()
        except Exception:
            _oops('install export')
        try:
            exportMaps()
        except Exception:
            _oops('install maps')
        try:
            # 车辆数据要到车库初始化后才齐，延迟导出
            try:
                import BigWorld as _bw
                _bw.callback(45.0, exportVehicles)
            except Exception:
                exportVehicles()
        except Exception:
            _oops('install vehicles')
        try:
            if applyNoRenderClamp():
                done.append('sight')
        except Exception:
            _oops('install sight')

        try:
            if _applyWinsPerBoxFix():
                done.append('lootboxWins')
        except Exception:
            _oops('install lootboxWins')

        try:
            from gui.mods.offhangar2 import lootboxes as _loot
            if _patch(_loot, 'registerBattleResult', _wrapBattleResult):
                done.append('lootbox+')
        except Exception:
            _oops('install lootbox+')

        try:
            if _patch(fake_server, '_cmdReturnCrew', _wrapReturnCrew):
                done.append('returnCrew')
        except Exception:
            _oops('install returnCrew')

        try:
            if _patch(shooting, 'fireAt', _wrapFireAt):
                done.append('botsSilent')
        except Exception:
            _oops('install botsSilent')
        try:
            _spgTryInstall()
            done.append('spgHullTurn')
        except Exception:
            _oops('install spg')

        try:
            _crewRequestTimer[0] = BigWorld.callback(3.0, _crewRequestTick)
            done.append('crewRequest')
        except Exception:
            _oops('install crewRequest')

        _installed[0] = True
        try:
            log.info('ai-fix stats: %s installed - %s', VERSION, ', '.join(done) or 'nothing')
        except Exception:
            pass
        return True
    except Exception:
        _oops('install')
        uninstall()
        return False


def uninstall():
    _installed[0] = False
    for owner, name, original, replacement in reversed(_hooks):
        try:
            if _current(owner, name) is replacement:
                setattr(owner, name, original)
        except Exception:
            pass
    del _hooks[:]


def status():
    return {
        'version': VERSION,
        'installed': _installed[0],
        'hooks': len(_hooks),
        'errors': dict(_EXC),
    }
