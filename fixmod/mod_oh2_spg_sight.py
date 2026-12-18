# -*- coding: utf-8 -*-
# OH2 SPG-only far sight. No polling: one-shot retries on battle.enter, restore on leave.
import BigWorld
from gui.mods.offhangar2 import battle, config, bots, log

TAG = '[oh2-spg-sight]'
STOCK_RANGE = 565.0
_state = {'gen': 0, 'installed': False}

def _player_class():
    try:
        avatar = BigWorld.player()
        veh = avatar.getVehicleAttached() if avatar is not None else None
        if veh is None:
            return ''
        return bots._getVehicleClass(veh.typeDescriptor) or ''
    except Exception:
        return ''

def _set_range(value):
    try:
        old = getattr(config, 'SPOTTING_MAX_RENDER', None)
        if old is None or abs(float(old) - float(value)) > 0.01:
            config.SPOTTING_MAX_RENDER = float(value)
            log.info('%s range %r -> %.1f', TAG, old, value)
    except Exception:
        log.exc('%s set range', TAG)

def _restore(why):
    _state['gen'] += 1
    _set_range(STOCK_RANGE)
    log.info('%s restored %.1f (%s)', TAG, STOCK_RANGE, why)

def _begin(why):
    _state['gen'] += 1
    gen = _state['gen']
    _retry(gen, 0, why)

def _retry(gen, attempt, why):
    if gen != _state['gen']:
        return
    if not getattr(battle, '_inBattle', False):
        return
    cls = _player_class()
    if cls:
        _set_range(0.0 if cls == 'spg' else STOCK_RANGE)
        log.info('%s class=%s attempt=%d (%s)', TAG, cls, attempt, why)
        return
    if attempt < 20:
        try:
            BigWorld.callback(1.0, lambda: _retry(gen, attempt + 1, why))
        except Exception:
            log.exc('%s retry', TAG)

def _install():
    if _state['installed']:
        return
    original_enter = getattr(battle, 'enter', None)
    original_leave = getattr(battle, 'leave', None)
    if original_enter is None:
        return

    def enter(*args, **kwargs):
        result = original_enter(*args, **kwargs)
        _begin('enter')
        return result

    enter._oh2SpgSight = True
    battle.enter = enter

    if original_leave is not None:
        def leave(*args, **kwargs):
            result = original_leave(*args, **kwargs)
            _restore('leave')
            return result
        leave._oh2SpgSight = True
        battle.leave = leave

    _state['installed'] = True
    log.info('%s installed (SPG only, no polling)', TAG)
    if getattr(battle, '_inBattle', False):
        _begin('already-in-battle')

try:
    _install()
except Exception:
    log.exc('%s load', TAG)
