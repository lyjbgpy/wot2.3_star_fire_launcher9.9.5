# -*- coding: utf-8 -*-
# mod_oh2_battle_chat.py
#
# 战斗发言：开局后队友和敌人会在战斗聊天里说话。
# 台词来自 游戏目录\mods\configs\oh2_chat_lines.txt（启动器「战斗发言」页生成）。
# 开关：config.BOTS_CHAT_ENABLED

import os
import random

import BigWorld

from gui.mods.offhangar2 import battle, config, log

REL = os.path.join('mods', 'configs', 'oh2_chat_lines.txt')

_events = {}
_names = {'ally': [], 'enemy': []}
_installed = {'battle': False, 'polling': False, 'started': False}
_first = {'done': False}
_started_at = [0.0]
_recent_events = []
_cooldowns = {}
_combat = {'hit': 0.0, 'kill': 0.0, 'ally_death': 0.0, 'enemy_death': 0.0}
_last_forced = [0.0]
_spot_state = {'player': False, 'seen': set()}
_action_state = {'fire': False, 'track': False, 'cap': False}
_last_hit = {'vid': 0, 'attacker': 0, 'at': 0.0}
_kill_times = []
_low_hp = {'state': False}
_esports = {'first_kill': False, 'first_death': False}

ALLY_EVENTS = [u'肉侦', u'占家', u'回防', u'进攻', u'防守', u'请求支援', u'发现敌人',
               u'掩护我', u'撤退', u'感谢', u'道歉', u'骂队友', u'闲聊', u'装填完毕']
ENEMY_EVENTS = [u'嘲讽敌人', u'欺骗敌人', u'骂队友', u'闲聊', u'进攻', u'防守',
                u'发现敌人', u'装填完毕']
COMMON_EVENTS = [u'开局', u'发现敌人', u'被击中', u'击毁敌人', u'队友阵亡',
                 u'装填完毕', u'残局', u'闲聊']


def _game_root():
    try:
        d = os.getcwd()
    except Exception:
        return os.getcwd()
    for _ in range(5):
        if os.path.isdir(os.path.join(d, 'mods')):
            return d
        parent = os.path.dirname(d)
        if parent == d:
            break
        d = parent
    return os.getcwd()


def _load_lines():
    global _events
    _events = {}
    path = os.path.join(_game_root(), REL)
    if not os.path.isfile(path):
        log.err('battle-chat: %s not found', path)
        return False
    try:
        current = None
        with open(path, 'rb') as f:
            for raw in f:
                line = raw.decode('utf-8').strip()
                if not line or line.startswith('#'):
                    continue
                if line.startswith('[') and (']' in line):
                    end = line.find(']')
                    current = line[1:end].strip()
                    rest = line[end + 1:].strip()
                    _events[current] = {'lines': [], 'tags': rest.split() if rest else []}
                elif current is not None:
                    _events[current]['lines'].append(line)
        log.info('battle-chat: loaded %d events', len(_events))
        return True
    except Exception:
        log.exc('battle-chat: load')
        return False


def _vehicle_name(entity):
    try:
        descr = getattr(entity, 'typeDescriptor', None)
        vtype = getattr(descr, 'type', None)
        name = getattr(vtype, 'userString', None) or getattr(vtype, 'name', '')
        return name or u'?'
    except Exception:
        return u'?'


def _nick_name(entity):
    try:
        candidates = []
        for attr in ('name', 'playerName', 'userName'):
            candidates.append(getattr(entity, attr, None))
        info = getattr(entity, 'publicInfo', None)
        if info is not None:
            for attr in ('name', 'playerName'):
                candidates.append(getattr(info, attr, None))
        for value in candidates:
            if value and isinstance(value, basestring):
                return value
    except Exception:
        pass
    return u''


def _player_label():
    try:
        avatar = BigWorld.player()
        ent = BigWorld.entities.get(getattr(avatar, 'playerVehicleID', 0))
        if ent is not None:
            return _speaker_label({'nick': _nick_name(ent), 'tank': _vehicle_name(ent)})
        return _speaker_label({'nick': getattr(avatar, 'name', '') or u'', 'tank': u''})
    except Exception:
        return u''


def _label_for_vehicle(vid):
    try:
        ent = BigWorld.entities.get(vid)
        if ent is not None:
            return _speaker_label({'nick': _nick_name(ent), 'tank': _vehicle_name(ent)})
    except Exception:
        pass
    return u''


def _speaker_label(entry):
    if isinstance(entry, dict):
        nick = entry.get('nick') or u''
        tank = entry.get('tank') or u''
        if nick and tank:
            return nick + u'（' + tank + u'）'
        return nick or tank
    return entry or u''


def _collect_names():
    _names['ally'] = []
    _names['enemy'] = []
    try:
        avatar = BigWorld.player()
        team = getattr(avatar, 'team', 0)
        arena = getattr(avatar, 'arena', None)
        vehicles = getattr(arena, 'vehicles', None) if arena is not None else None
        my_vid = getattr(avatar, 'playerVehicleID', 0)
        my_tank = u''
        try:
            my_descr = getattr(avatar, 'vehicleTypeDescriptor', None)
            my_type = getattr(my_descr, 'type', None)
            my_tank = getattr(my_type, 'userString', u'') or u''
        except Exception:
            my_tank = u''
        if not my_tank:
            try:
                my_ent = BigWorld.entities.get(my_vid)
                my_tank = _vehicle_name(my_ent) if my_ent is not None else u''
            except Exception:
                my_tank = u''
        my_name = getattr(avatar, 'name', u'') or u''
        if vehicles:
            for vid, v in vehicles.items():
                if vid == my_vid:
                    continue
                if not v.get('isAlive', True):
                    continue
                eteam = v.get('team')
                if eteam is None:
                    continue
                ent = BigWorld.entities.get(vid)
                vtype = v.get('vehicleType')
                tank = u''
                if vtype is not None:
                    tank = getattr(vtype, 'userString', None) or u''
                if not tank:
                    try:
                        from items import vehicles as _veh
                        cd = v.get('typeCompDescr', 0)
                        if not cd:
                            cd = getattr(vtype, 'compactDescr', 0)
                        if cd:
                            vt = _veh.getVehicleType(cd)
                            tank = getattr(vt, 'userString', None) or getattr(vt, 'name', u'') or u''
                    except Exception:
                        tank = u''
                if not tank and ent is not None:
                    tank = _vehicle_name(ent)
                if not tank and vtype is not None:
                    tank = getattr(vtype, 'name', u'') or u''
                if tank and u':' in tank:
                    tank = tank.split(u':')[-1]
                nick = v.get('name') or v.get('playerName') or u''
                if not nick and ent is not None:
                    nick = _nick_name(ent)
                if nick == my_name or nick == u'player':
                    nick = u''
                # 昵称为空、且车型和玩家一样，直接跳过，避免 AI 用玩家的车型发言
                if not nick and tank and tank == my_tank:
                    continue
                data = {'nick': nick, 'tank': tank}
                if eteam == team:
                    _names['ally'].append(data)
                else:
                    _names['enemy'].append(data)
    except Exception:
        log.exc('battle-chat: names')
    log.info('battle-chat: %d allies, %d enemies', len(_names['ally']), len(_names['enemy']))


def _battle_view(gui):
    try:
        entry = gui
        try:
            from messenger.m_constants import MESSENGER_SCOPE
            entry = gui.getEntry(MESSENGER_SCOPE.BATTLE)
        except Exception:
            entry = gui
        names = [n for n in dir(entry) if n.endswith('__view') and n.startswith('_')]
        for name in names:
            try:
                view = getattr(entry, name)()
            except Exception:
                log.exc('battle-chat: view %s' % name)
                view = None
            if view is not None:
                log.info('battle-chat: view %r via %s', view, name)
                return view
        log.info('battle-chat: no view on %r names=%r', entry, names)
    except Exception:
        log.exc('battle-chat: battle view')
    return None


def _say(text, side='ally', is_self=False):
    if is_self and not getattr(config, 'BOTS_CHAT_SELF_ENABLED', False):
        log.info('battle-chat: self speech disabled')
        return
    try:
        ally_color = getattr(config, 'BOTS_CHAT_ALLY_COLOR', 'green')
        enemy_color = getattr(config, 'BOTS_CHAT_ENEMY_COLOR', 'red')
        self_color = getattr(config, 'BOTS_CHAT_SELF_COLOR', 'brown')
    except Exception:
        ally_color, enemy_color, self_color = 'green', 'red', 'brown'
    color = self_color if is_self else (ally_color if side == 'ally' else enemy_color)
    if color not in ('white', 'black', 'green', 'red', 'brown'):
        color = 'brown' if is_self else ('green' if side == 'ally' else 'red')
    log.info('battle-chat: say %s', text)
    _dbg(u'say %s' % text)
    try:
        from messenger import MessengerEntry
        gui = MessengerEntry.g_instance.gui
        if gui is not None:
            view = _battle_view(gui)
            if view is not None and hasattr(view, 'addMessage'):
                if color == 'white':
                    try:
                        view.as_showWhiteMessageS(text, '')
                        log.info('battle-chat: sent color=white %s', text)
                        _dbg('sent color=white')
                        return
                    except Exception:
                        _dbg('white style unsupported')
                        color = 'black'
                view.addMessage(text, fillColor=color)
                log.info('battle-chat: sent color=%s %s', color, text)
                _dbg('sent color=%s' % color)
                return
            gui.addClientMessage(text, False)
            log.info('battle-chat: sent default %s', text)
            return
    except Exception:
        log.exc('battle-chat: addClientMessage')
    try:
        from gui import SystemMessages
        SystemMessages.pushMessage(text, SystemMessages.SM_TYPE.Information)
    except Exception:
        pass


def _attacker_nick():
    try:
        aid = _last_hit.get('attacker', 0)
        me = getattr(BigWorld.player(), 'playerVehicleID', 0)
        if aid == me or not aid:
            return getattr(BigWorld.player(), 'name', u'') or u'玩家'
        ent = BigWorld.entities.get(aid)
        if ent is not None:
            return _nick_name(ent) or u'敌人'
    except Exception:
        pass
    return u'敌人'


def _random_nick(side, fallback):
    try:
        me = getattr(BigWorld.player(), 'name', u'') or u''
        pool = _names.get(side) or []
        pool = [x for x in pool if x and x.get('nick')]
        pool = [x for x in pool if x.get('nick') not in (me, u'player')]
        if pool:
            return random.choice(pool).get('nick')
    except Exception:
        pass
    return fallback


def _pick_line(event, side='ally'):
    data = _events.get(event)
    if not data:
        return None
    lines = data.get('lines')
    if not lines:
        return None
    line = random.choice(lines)
    try:
        player = getattr(BigWorld.player(), 'name', '') or u'车长'
    except Exception:
        player = u'车长'
    line = line.replace(u'{player}', player)
    line = line.replace(u'{attacker}', _attacker_nick())
    line = line.replace(u'{ally}', _random_nick('ally', u'队友'))
    line = line.replace(u'{enemy}', _random_nick('enemy', u'敌人'))
    line = line.replace(u'{other}', _random_nick(side, u'队友'))
    return line

def _available(event, now):
    cd = 45.0 if event == u'被击中' else (90.0 if event == u'请求支援' else
         (30.0 if event in (u'嘲讽敌人', u'击毁敌人') else 18.0))
    return now - _cooldowns.get(event, 0.0) >= cd


def _forced(event):
    now = BigWorld.time()
    if now - _last_forced[0] < 4.0:
        return
    if not getattr(config, 'BOTS_CHAT_ENABLED', True):
        return
    forced_side = 'enemy' if (event.endswith(u'-敌人') or event.endswith(u'-敌方')) else 'ally'
    line = _pick_line(event, forced_side)
    if not line:
        return
    if event.endswith(u'-自己'):
        side = 'ally'
        prefix = u''
        speaker = _player_label()
    elif event.endswith(u'-敌人') or event.endswith(u'-敌方'):
        side = 'enemy'
        prefix = u'敌方 '
        names = _names['enemy'] or []
        speaker = _speaker_label(random.choice(names)) if names else u''
    else:
        side = 'ally'
        prefix = u'队友 '
        names = _names['ally'] or []
        speaker = _speaker_label(random.choice(names)) if names else u''
    if not speaker:
        speaker = u''
    if not speaker:
        if event.endswith(u'-自己'):
            pass
        else:
            return
    if speaker:
        text = prefix + speaker + u'：' + line
    else:
        text = (u'队友' if side == 'ally' else u'敌方') + u'：' + line
    _last_forced[0] = now
    _say(text, side, event.endswith(u'-自己'))
    _dbg('forced %s' % event)


def _maybe_action(kind):
    try:
        elapsed = BigWorld.time() - _started_at[0] if _started_at[0] else 0.0
        if elapsed < 20.0:
            return
    except Exception:
        pass
    try:
        chance = int(getattr(config, 'BOTS_CHAT_EVENT_CHANCE', 35))
    except Exception:
        chance = 35
    if random.randint(1, 100) > chance:
        return
    options = {
        'hit_enemy': [(u'打中敌人-队友', 45), (u'打中敌人-敌人', 35), (u'打中敌人-自己', 20)],
        'got_hit': [(u'敌人打中玩家-队友', 40), (u'敌人打中玩家-敌人', 30), (u'敌人打中玩家-自己', 30)],
        'spot_enemy': [(u'点亮敌人-队友', 40), (u'点亮敌人-敌人', 30), (u'点亮敌人-自己', 30)],
        'got_spot': [(u'玩家被点亮-队友', 40), (u'玩家被点亮-敌人', 30), (u'玩家被点亮-自己', 30)],
        'kill': [(u'玩家击毁-队友', 40), (u'玩家击毁-敌人', 30), (u'玩家击毁-自己', 30)],
        'player_dead': [(u'玩家被击毁-队友', 40), (u'玩家被击毁-敌人', 30), (u'玩家被击毁-自己', 30)],
        'fire': [(u'玩家着火-队友', 40), (u'玩家着火-敌人', 30), (u'玩家着火-自己', 30)],
        'track': [(u'玩家被断带-队友', 40), (u'玩家被断带-敌人', 30), (u'玩家被断带-自己', 30)],
        'cap': [(u'玩家占家-队友', 40), (u'玩家占家-敌人', 30), (u'玩家占家-自己', 30)],
        'player_module': [(u'玩家模块受伤-队友', 40), (u'玩家模块受伤-敌人', 30), (u'玩家模块受伤-自己', 30)],
        'enemy_module': [(u'敌人模块受伤-队友', 40), (u'敌人模块受伤-敌人', 30), (u'敌人模块受伤-自己', 30)],
        'ally_hit': [(u'被击中', 100)],
        'enemy_fire': [(u'敌人着火-队友', 40), (u'敌人着火-敌人', 30), (u'敌人着火-自己', 30)],
        'enemy_track': [(u'敌人断带-队友', 40), (u'敌人断带-敌人', 30), (u'敌人断带-自己', 30)],
        'enemy_killed': [(u'敌人被击毁-队友', 50), (u'敌人被击毁-敌人', 30), (u'敌人被击毁-自己', 20)],
        'low_hp': [(u'玩家残血-队友', 40), (u'玩家残血-敌人', 30), (u'玩家残血-自己', 30)],
        'multikill': [(u'玩家连续击杀-队友', 50), (u'玩家连续击杀-敌人', 30), (u'玩家连续击杀-自己', 20)],
        'team_damage_out': [(u'玩家误伤队友-队友', 50), (u'玩家误伤队友-敌人', 30), (u'玩家误伤队友-自己', 20)],
        'team_damage_in': [(u'队友误伤玩家-队友', 50), (u'队友误伤玩家-敌人', 30), (u'队友误伤玩家-自己', 20)],
        'surrounded': [(u'玩家被包围-队友', 40), (u'玩家被包围-敌人', 30), (u'玩家被包围-自己', 30)],
        'ally_low': [(u'队友残血-队友', 50), (u'队友残血-敌人', 30), (u'队友残血-自己', 20)],
        'enemy_low': [(u'敌人残血-队友', 40), (u'敌人残血-敌人', 30), (u'敌人残血-自己', 30)],
        'player_artillery': [(u'玩家被火炮击中-队友', 40), (u'玩家被火炮击中-敌人', 30), (u'玩家被火炮击中-自己', 30)],
        'kill_artillery': [(u'玩家击毁火炮-队友', 50), (u'玩家击毁火炮-敌人', 30), (u'玩家击毁火炮-自己', 20)],
        'cap_done': [(u'玩家占点完成-队友', 50), (u'玩家占点完成-敌人', 30), (u'玩家占点完成-自己', 20)],
        'triple_kill': [(u'玩家三杀-队友', 50), (u'玩家三杀-敌人', 30), (u'玩家三杀-自己', 20)],
        'super_kill': [(u'玩家超神-队友', 50), (u'玩家超神-敌人', 30), (u'玩家超神-自己', 20)],
        'one_vs_five': [(u'玩家一打五-队友', 40), (u'玩家一打五-敌人', 30), (u'玩家一打五-自己', 30)],
        'first_kill': [(u'玩家首杀-队友', 50), (u'玩家首杀-敌人', 30), (u'玩家首杀-自己', 20)],
        'first_death': [(u'玩家送一血-队友', 50), (u'玩家送一血-敌人', 30), (u'玩家送一血-自己', 20)],
        'almost_win': [(u'胜利在望-队友', 50), (u'胜利在望-敌人', 30), (u'胜利在望-自己', 20)],
    }.get(kind)
    if not options:
        return
    total = sum(w for e, w in options)
    roll = random.randint(1, total)
    event = options[-1][0]
    for e, w in options:
        roll -= w
        if roll <= 0:
            event = e
            break
    BigWorld.callback(random.uniform(0.8, 2.5), lambda: _forced(event))


def _poll_spotting():
    try:
        if not getattr(battle, '_inBattle', False):
            return
        from gui.mods.offhangar2 import spotting
        seen = set()
        for team, data in getattr(spotting, '_spottedBy', {}).items():
            seen.update(data.keys())
        new = seen - _spot_state['seen']
        _spot_state['seen'] = seen
        if new:
            _maybe_action('spot_enemy')
        try:
            spotted = bool(spotting._state.get('playerSpotted'))
        except Exception:
            spotted = False
        if spotted and not _spot_state['player']:
            _maybe_action('got_spot')
        _spot_state['player'] = spotted

        ctx = _battle_context()
        if ctx.get('fire_self') and not _action_state['fire']:
            _maybe_action('fire')
        _action_state['fire'] = bool(ctx.get('fire_self'))
        if ctx.get('track_self') and not _action_state['track']:
            _maybe_action('track')
        _action_state['track'] = bool(ctx.get('track_self'))

        if ctx.get('fire_enemy') and not _action_state.get('fire_enemy'):
            _maybe_action('enemy_fire')
        _action_state['fire_enemy'] = bool(ctx.get('fire_enemy'))
        if ctx.get('track_enemy') and not _action_state.get('track_enemy'):
            _maybe_action('enemy_track')
        _action_state['track_enemy'] = bool(ctx.get('track_enemy'))

        if ctx['hp'] < 0.15 and ctx['elapsed'] > 30 and not _low_hp['state']:
            _maybe_action('low_hp')
        _low_hp['state'] = ctx['hp'] < 0.15

        if ctx.get('enemy_near', 0) >= 3 and not _action_state.get('one_vs_five'):
            _maybe_action('one_vs_five')
        _action_state['one_vs_five'] = ctx.get('enemy_near', 0) >= 3
        if ctx.get('enemy_near', 0) >= 2 and not _action_state.get('surrounded'):
            _maybe_action('surrounded')
        _action_state['surrounded'] = ctx.get('enemy_near', 0) >= 2
        if ctx['elapsed'] > 30 and ctx.get('ally_low') and not _action_state.get('ally_low'):
            _maybe_action('ally_low')
        _action_state['ally_low'] = bool(ctx.get('ally_low'))
        if ctx['elapsed'] > 30 and ctx.get('enemy_low') and not _action_state.get('enemy_low'):
            _maybe_action('enemy_low')
        _action_state['enemy_low'] = bool(ctx.get('enemy_low'))

        if ctx.get('enemy', 99) <= 1 and ctx['elapsed'] > 120 and not _action_state.get('almost_win'):
            _maybe_action('almost_win')
        _action_state['almost_win'] = ctx.get('enemy', 99) <= 1
        if ctx.get('cap') and not _action_state.get('cap_done'):
            _maybe_action('cap_done')
        _action_state['cap_done'] = ctx.get('cap', False)

        cap = False
        try:
            player = BigWorld.player()
            my_ent = BigWorld.entities.get(getattr(player, 'playerVehicleID', 0))
            my_pos = getattr(my_ent, 'position', None)
            arena = getattr(player, 'arena', None)
            if my_pos is not None and arena is not None:
                for base in getattr(arena, 'teamBases', []) or []:
                    points = getattr(base, 'capturePoints', 0) or 0
                    bpos = getattr(base, 'position', None)
                    if points <= 0 or bpos is None:
                        continue
                    if (bpos - my_pos).length < 30.0:
                        cap = True
                        break
        except Exception:
            pass
        if cap and not _action_state['cap']:
            _maybe_action('cap')
        _action_state['cap'] = cap
    except Exception:
        pass
    BigWorld.callback(1.5, _poll_spotting)


def _on_damage(targetID, attackerID, damage):
    try:
        combat = _combat
        now = BigWorld.time()
        player = BigWorld.player()
        me = getattr(player, 'playerVehicleID', 0)
        my_team = getattr(player, 'team', 0)
        arena = getattr(player, 'arena', None)
        vehicles = getattr(arena, 'vehicles', None) if arena is not None else None
        target = vehicles.get(targetID) if vehicles else None

        if targetID == me:
            combat['hit'] = now
            _maybe_action('got_hit')
            try:
                atk_ent = BigWorld.entities.get(attackerID)
                atk_descr = getattr(atk_ent, 'typeDescriptor', None)
                atk_type = getattr(atk_descr, 'type', None)
                if atk_type is not None and 'SPG' in (getattr(atk_type, 'tags', []) or []):
                    _maybe_action('player_artillery')
            except Exception:
                pass
            max_hp = float(target.get('maxHealth', 1) or 1) if target else 1.0
            if max_hp > 0 and damage / max_hp >= 0.2:
                _maybe_action('player_module')

        if target is None:
            return
        if attackerID == me and targetID != me and damage > 0 and target.get('team') != my_team:
            _maybe_action('hit_enemy')
            max_hp = float(target.get('maxHealth', 1) or 1)
            if max_hp > 0 and damage / max_hp >= 0.2:
                _maybe_action('enemy_module')
        if target.get('isAlive', True):
            return
        attacker = vehicles.get(attackerID) if vehicles else None
        if target.get('team') == my_team:
            if attackerID == me and targetID != me and damage > 0:
                _maybe_action('team_damage_out')
            elif attacker is not None and attacker.get('team') == my_team and targetID == me and attackerID != me:
                _maybe_action('team_damage_in')
            if targetID != me:
                _last_hit['vid'] = targetID
                _last_hit['attacker'] = attackerID
                _last_hit['at'] = now
                _maybe_action('ally_hit')
            combat['ally_death'] = now
            if targetID == me:
                combat['ammo_self'] = now
                _maybe_action('player_dead')
                if not _esports['first_death']:
                    _esports['first_death'] = True
                    _maybe_action('first_death')
        else:
            combat['enemy_death'] = now
            if attackerID == me:
                _maybe_action('enemy_killed')
                combat['kill'] = now
                combat['ammo_enemy'] = now
                _maybe_action('kill')
                try:
                    victim_ent = BigWorld.entities.get(targetID)
                    v_descr = getattr(victim_ent, 'typeDescriptor', None)
                    v_type = getattr(v_descr, 'type', None)
                    if v_type is not None and 'SPG' in (getattr(v_type, 'tags', []) or []):
                        _maybe_action('kill_artillery')
                except Exception:
                    pass
                _kill_times.append(now)
                while _kill_times and now - _kill_times[0] > 10.0:
                    _kill_times.pop(0)
                if len(_kill_times) == 2:
                    _maybe_action('multikill')
                elif len(_kill_times) == 3:
                    _maybe_action('triple_kill')
                elif len(_kill_times) >= 4:
                    _maybe_action('super_kill')
                if not _esports['first_kill']:
                    _esports['first_kill'] = True
                    _maybe_action('first_kill')
    except Exception:
        pass


def _battle_context():
    ctx = {'side': '', 'elapsed': 0.0, 'ally': 0, 'enemy': 0, 'hp': 1.0, 'near_end': False,
           'dist': 999.0, 'base_alert': False, 'cap': False,
           'fire_self': False, 'fire_enemy': False,
           'track_self': False, 'track_enemy': False,
           'ammo_self': False, 'ammo_enemy': False, 'light': 0, 'enemy_near': 0, 'ally_low': 0, 'enemy_low': 0}
    try:
        now = BigWorld.time()
        ctx['elapsed'] = max(0.0, now - _started_at[0]) if _started_at[0] else 0.0
        player = BigWorld.player()
        arena = getattr(player, 'arena', None)
        vehicles = getattr(arena, 'vehicles', None) if arena is not None else None
        my_team = getattr(player, 'team', 0)
        if vehicles:
            for v in vehicles.values():
                if not v.get('isAlive', True):
                    continue
                if v.get('team') == my_team:
                    ctx['ally'] += 1
                    try:
                        vt = v.get('vehicleType')
                        tags = getattr(vt, 'tags', []) or []
                        if 'lightTank' in tags:
                            ctx['light'] += 1
                    except Exception:
                        pass
                else:
                    ctx['enemy'] += 1
            mine = vehicles.get(getattr(player, 'playerVehicleID', 0))
            if mine:
                max_hp = float(mine.get('maxHealth', 1) or 1)
                ctx['hp'] = max(0.0, min(1.0, float(mine.get('health', max_hp)) / max_hp))
        end = getattr(arena, 'periodEndTime', 0) if arena is not None else 0
        if end:
            if end > 100000:
                ctx['near_end'] = (end - now) < 120
            else:
                ctx['near_end'] = end < 120

        try:
            me = getattr(player, 'playerVehicleID', 0)
            my_ent = BigWorld.entities.get(me)
            my_pos = getattr(my_ent, 'position', None)
            if vehicles and my_pos is not None:
                best = 999.0
                for vid, v in vehicles.items():
                    if v.get('team') == my_team or not v.get('isAlive', True):
                        continue
                    ent = BigWorld.entities.get(vid)
                    pos = getattr(ent, 'position', None)
                    if pos is None:
                        continue
                    d = (pos - my_pos).length
                    if d < 60.0:
                        ctx['enemy_near'] += 1
                    if d < best:
                        best = d
                ctx['dist'] = best
                for vid, v in vehicles.items():
                    if not v.get('isAlive', True):
                        continue
                    hp = float(v.get('health', 0) or 0)
                    mhp = float(v.get('maxHealth', 1) or 1)
                    if hp <= 0 or mhp <= 0 or hp / mhp >= 0.2:
                        continue
                    if v.get('team') == my_team:
                        ctx['ally_low'] = vid
                    else:
                        ctx['enemy_low'] = vid
        except Exception:
            pass

        try:
            me = getattr(player, 'playerVehicleID', 0)
            my_ent = BigWorld.entities.get(me)
            if my_ent is not None:
                fire = getattr(my_ent, 'isOnFire', False)
                ctx['fire_self'] = bool(fire() if callable(fire) else fire)
                flag = getattr(my_ent, 'isTrackBroken', False)
                ctx['track_self'] = bool(flag() if callable(flag) else flag)
            if vehicles:
                best = 999.0
                best_ent = None
                for vid, v in vehicles.items():
                    if v.get('team') == my_team or not v.get('isAlive', True):
                        continue
                    ent = BigWorld.entities.get(vid)
                    pos = getattr(ent, 'position', None)
                    if pos is None:
                        continue
                    d = (pos - getattr(my_ent, 'position', pos)).length
                    if d < best:
                        best = d
                        best_ent = ent
                if best_ent is not None and best <= 300.0:
                    fire = getattr(best_ent, 'isOnFire', False)
                    ctx['fire_enemy'] = bool(fire() if callable(fire) else fire)
                    flag = getattr(best_ent, 'isTrackBroken', False)
                    ctx['track_enemy'] = bool(flag() if callable(flag) else flag)
        except Exception:
            pass

        try:
            for base in getattr(arena, 'teamBases', []) or []:
                team = getattr(base, 'team', 0)
                points = getattr(base, 'capturePoints', 0) or 0
                if team == my_team and points > 0:
                    ctx['base_alert'] = True
                elif team != my_team and points > 0:
                    ctx['cap'] = True
        except Exception:
            pass
    except Exception:
        pass
    return ctx


def _value(name, ctx, now):
    if name == 'time':
        return ctx['elapsed']
    if name == 'ally':
        return ctx['ally']
    if name == 'enemy':
        return ctx['enemy']
    if name == 'hp':
        return ctx['hp']
    if name == 'dist':
        return ctx['dist']
    if name == 'light':
        return ctx['light']
    return None


def _match_tags(tags, ctx, now):
    for tok in tags:
        if tok.startswith('side='):
            want = tok[5:].strip()
            if want == 'both':
                continue
            if want != ctx.get('side', ''):
                return False
            continue
        if tok == 'hit' and not (now - _combat['hit'] < 8.0):
            return False
        if tok == 'kill' and not (now - _combat['kill'] < 10.0):
            return False
        if tok == 'ally_dead' and not (now - _combat['ally_death'] < 10.0):
            return False
        if tok == 'enemy_dead' and not (now - _combat['enemy_death'] < 10.0):
            return False
        if tok == 'base_alert' and not ctx['base_alert']:
            return False
        if tok == 'cap' and not ctx['cap']:
            return False
        if tok in ('fire_self', 'fire_enemy', 'track_self', 'track_enemy'):
            if not ctx.get(tok, False):
                return False
            continue
        if tok == 'ammo_self' and not (now - _combat.get('ammo_self', 0) < 12.0):
            return False
        if tok == 'ammo_enemy' and not (now - _combat.get('ammo_enemy', 0) < 12.0):
            return False
        if tok in ('hit', 'kill', 'ally_dead', 'enemy_dead', 'base_alert', 'cap', 'ammo_self', 'ammo_enemy'):
            continue
        op = None
        for candidate in ('>=', '<=', '>', '<', '='):
            if candidate in tok:
                op = candidate
                break
        if op is None:
            continue
        left, right = tok.split(op, 1)
        lv = _value(left.strip(), ctx, now)
        rv = _value(right.strip(), ctx, now)
        if rv is None:
            try:
                rv = float(right)
            except Exception:
                continue
        if lv is None:
            continue
        if op == '>=' and not (lv >= rv):
            return False
        if op == '<=' and not (lv <= rv):
            return False
        if op == '>' and not (lv > rv):
            return False
        if op == '<' and not (lv < rv):
            return False
        if op == '=' and not (lv == rv):
            return False
    return True


def _choose_event(side, ctx, now):
    global _recent_events
    opening = ctx['elapsed'] < 45
    late = ctx['elapsed'] > 420 or (0 < ctx['ally'] <= 2) or ctx['near_end']

    phase = []
    if opening:
        phase = [u'开局', u'肉侦', u'占家', u'回防', u'进攻', u'防守', u'发现敌人', u'闲聊']
    elif late:
        phase = [u'残局', u'撤退', u'请求支援', u'进攻', u'防守', u'嘲讽敌人',
                 u'感慨', u'抱怨']
    else:
        phase = [u'发现敌人', u'进攻', u'防守', u'肉侦',
                 u'占家', u'闲聊', u'骂队友', u'嘲讽敌人',
                 u'垃圾话', u'抱怨', u'感慨', u'科普', u'吹牛', u'广告',
                 u'感谢', u'道歉', u'掩护我']

    if ctx['elapsed'] < 420:
        phase = [e for e in phase if e != u'残局']

    pool = []
    for e in phase:
        if e in _events and _available(e, now) and _match_tags(_events[e]['tags'], ctx, now):
            pool.append((5.0, e))

    if now - _combat['hit'] < 8.0:
        if ctx['hp'] < 0.5:
            pool.append((30.0, u'请求支援'))
        pool.append((40.0, u'敌人打中玩家-队友'))
        pool.append((40.0, u'敌人打中玩家-敌人'))
        pool.append((12.0, u'被击中'))

    if now - _combat['kill'] < 10.0:
        pool.append((40.0, u'玩家击毁-队友'))
        pool.append((40.0, u'玩家击毁-敌方'))
        if side == 'ally':
            pool.append((15.0, u'击毁敌人'))
        else:
            pool.append((12.0, u'队友阵亡'))

    if now - _combat['ally_death'] < 10.0:
        if side == 'ally':
            pool.append((15.0, u'队友阵亡'))
        else:
            pool.append((12.0, u'嘲讽敌人'))

    if now - _combat['enemy_death'] < 10.0 and side == 'ally':
        pool.append((15.0, u'嘲讽敌人'))

    if ctx['hp'] < 0.3:
        pool.append((25.0, u'请求支援'))
        pool.append((20.0, u'掩护我'))
        pool.append((15.0, u'撤退'))

    if ctx.get('fire_self'):
        pool.append((45.0, u'玩家着火-队友'))
    if ctx.get('fire_enemy'):
        pool.append((45.0, u'敌人着火-队友'))
    if ctx.get('track_self'):
        pool.append((40.0, u'玩家被断带-队友'))
    if ctx.get('track_enemy'):
        pool.append((40.0, u'敌人断带-队友'))
    if now - _combat.get('ammo_self', 0) < 12.0:
        pool.append((45.0, u'玩家弹药架'))
    if now - _combat.get('ammo_enemy', 0) < 12.0:
        pool.append((45.0, u'敌人弹药架'))

    if ctx['near_end'] and ctx['elapsed'] >= 420:
        pool.append((40.0, u'残局'))

    pool = [(w, e) for (w, e) in pool if e in _events and _available(e, now) and _match_tags(_events[e]['tags'], ctx, now)
            and e not in _recent_events]
    if not pool:
        pool = [(1.0, e) for e in [u'闲聊', u'发现敌人', u'进攻'] if e in _events]

    total = sum(w for w, e in pool)
    if total <= 0:
        return None
    roll = random.uniform(0.0, total)
    pick = pool[-1][1]
    for w, e in pool:
        roll -= w
        if roll <= 0:
            pick = e
            break

    _cooldowns[pick] = now
    _recent_events.append(pick)
    if len(_recent_events) > 4:
        _recent_events.pop(0)
    return pick


def _speak_once(index=0):
    try:
        log.info('battle-chat: tick %d', index)
        if not getattr(config, 'BOTS_CHAT_ENABLED', True):
            log.info('battle-chat: disabled by config')
            return
        if len(_names['ally']) < 2 and len(_names['enemy']) < 2:
            _collect_names()
        try:
            if len(_names['ally']) + len(_names['enemy']) < 2 and _started_at[0] and BigWorld.time() - _started_at[0] < 40.0:
                return
        except Exception:
            pass
        if index == 0:
            event = u'开局'
            side = 'ally' if random.random() < 0.8 else 'enemy'
        else:
            side = 'ally' if random.random() < 0.8 else 'enemy'
            ctx = _battle_context()
            ctx['side'] = side
            _dbg('ctx t=%.0f ally=%d enemy=%d hp=%.2f' % (ctx['elapsed'], ctx['ally'], ctx['enemy'], ctx['hp']))
            event = _choose_event(side, ctx, BigWorld.time())
            if event is None:
                return

        line = _pick_line(event, side)
        if not line:
            log.info('battle-chat: no line for %s', event)
            return
        names = _names['ally'] if side == 'ally' else _names['enemy']
        prefix = u'队友 ' if side == 'ally' else u'敌方 '
        speaker = u''
        if event == u'被击中' and _last_hit['vid'] and BigWorld.time() - _last_hit['at'] < 8.0:
            speaker = _label_for_vehicle(_last_hit['vid'])
        elif names:
            speaker = _speaker_label(random.choice(names))
        if not speaker:
            try:
                if BigWorld.time() - _started_at[0] < 180.0:
                    return
            except Exception:
                pass
        if speaker:
            text = prefix + speaker + u'：' + line
        else:
            text = (u'队友' if side == 'ally' else u'敌方') + u'：' + line
        _say(text, side)
    except Exception:
        log.exc('battle-chat: speak')
        _dbg('speak exception')


def _burst():
    if not getattr(config, 'BOTS_CHAT_ENABLED', True):
        return
    try:
        _collect_names()
    except Exception:
        pass
    if not getattr(battle, '_inBattle', False):
        return
    try:
        total = len(_names['ally']) + len(_names['enemy'])
        elapsed = BigWorld.time() - _started_at[0] if _started_at[0] else 0.0
        if total < 4 and elapsed < 40.0:
            log.info('battle-chat: roster not ready (%d), retry in 3s', total)
            BigWorld.callback(3.0, _burst)
            return
    except Exception:
        pass
    try:
        window = int(getattr(config, 'BOTS_CHAT_WINDOW', 11))
        bmin = int(getattr(config, 'BOTS_CHAT_BURST_MIN', 1))
        bmax = int(getattr(config, 'BOTS_CHAT_BURST_MAX', 3))
        gap_min = int(getattr(config, 'BOTS_CHAT_GAP_MIN', 30))
        gap_max = int(getattr(config, 'BOTS_CHAT_GAP_MAX', 50))
    except Exception:
        window, bmin, bmax, gap_min, gap_max = 11, 1, 3, 30, 50

    if window < 1: window = 1
    if bmin < 1: bmin = 1
    if bmax < bmin: bmax = bmin
    if gap_min < 1: gap_min = 1
    if gap_max < gap_min: gap_max = gap_min

    count = random.randint(bmin, bmax)
    log.info('battle-chat: burst window=%ds count=%d', window, count)
    _dbg('burst window=%d count=%d' % (window, count))
    for _ in range(count):
        offset = random.uniform(0.0, float(window))
        use_first = not _first['done']
        if use_first:
            _first['done'] = True
        BigWorld.callback(offset, lambda f=use_first: _speak_once(0 if f else 1))
    gap = random.randint(gap_min, gap_max)
    BigWorld.callback(window + gap, _burst)


def _schedule():
    if not getattr(config, 'BOTS_CHAT_ENABLED', True):
        log.info('battle-chat: disabled')
        return
    if not _load_lines():
        return
    _collect_names()
    try:
        start = int(getattr(config, 'BOTS_CHAT_START', 5))
    except Exception:
        start = 3
    if start < 0: start = 0
    _started_at[0] = BigWorld.time()
    _names['ally'] = []
    _names['enemy'] = []
    _first['done'] = False
    _recent_events[:] = []
    _cooldowns.clear()
    _combat['hit'] = 0.0
    _combat['kill'] = 0.0
    _combat['ally_death'] = 0.0
    _combat['enemy_death'] = 0.0
    _last_hit['vid'] = 0
    _last_hit['attacker'] = 0
    _last_hit['at'] = 0.0
    _spot_state['seen'] = set()
    _spot_state['player'] = False
    _action_state['fire'] = False
    _action_state['track'] = False
    _action_state['cap'] = False
    _action_state['fire_enemy'] = False
    _action_state['track_enemy'] = False
    _low_hp['state'] = False
    _kill_times[:] = []
    _esports['first_kill'] = False
    _esports['first_death'] = False
    _action_state['one_vs_five'] = False
    _action_state['almost_win'] = False
    BigWorld.callback(2.0, _poll_spotting)
    log.info('battle-chat: battle started, first burst in %ds', start)
    _dbg('schedule start=%d' % start)
    BigWorld.callback(start, _burst)


def _dbg(msg):
    try:
        import time
        path = os.path.join(_game_root(), u'战斗发言状态.txt')
        with open(path, 'ab') as f:
            f.write((time.strftime('%H:%M:%S ') + msg + '\n').encode('utf-8'))
    except Exception:
        pass


def _mark_loaded():
    try:
        import time
        path = os.path.join(_game_root(), 'mods', 'configs', 'oh2_chat_loaded.txt')
        folder = os.path.dirname(path)
        if not os.path.isdir(folder):
            os.makedirs(folder)
        with open(path, 'wb') as f:
            f.write(time.strftime('loaded %Y-%m-%d %H:%M:%S').encode('utf-8'))
    except Exception:
        pass
    _dbg('loaded')


def _install():
    _mark_loaded()
    _dbg('install')
    if _installed['battle']:
        return
    try:
        from gui.mods.offhangar2 import shooting
        _orig_apply = shooting.applyDamage

        def _applyDamage(targetID, attackerID, damage, shell=None):
            result = _orig_apply(targetID, attackerID, damage, shell)
            _on_damage(targetID, attackerID, damage)
            return result

        shooting.applyDamage = _applyDamage
        log.info('battle-chat: damage hook ok')
    except Exception:
        log.exc('battle-chat: damage hook')

    original = getattr(battle, 'enter', None)
    if original is None:
        log.err('battle-chat: battle.enter missing')
        return

    def _poll():
        try:
            if getattr(battle, '_inBattle', False):
                if not _installed['started']:
                    _dbg('battle detected')
                    _installed['started'] = True
                    BigWorld.callback(12.0, _schedule)
                    _installed['polling'] = False
                    return
            if getattr(battle, '_inBattle', False) is False:
                _installed['started'] = False
        except Exception:
            log.exc('battle-chat: poll')
        BigWorld.callback(2.0, _poll)

    def enter(mapName, *args, **kwargs):
        result = original(mapName, *args, **kwargs)
        try:
            if not _installed['polling']:
                _installed['polling'] = True
                BigWorld.callback(2.0, _poll)
        except Exception:
            log.exc('battle-chat: schedule')
        return result

    enter._oh2Chat = True
    battle.enter = enter
    _installed['battle'] = True
    log.info('battle-chat: installed')


try:
    _install()
except Exception:
    log.exc('battle-chat: install')
