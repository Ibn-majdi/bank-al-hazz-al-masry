"""A second player on the real room service, for the ONLINE run of device_check.sh.

Makes a room and writes its code to the given file, waits for the phone, leaves so
the phone becomes the host, comes back by code and then plays as a guest: it asks for
a move at every decision and prints the list of decisions the phone writes.
"""
import json, re, sys, time, urllib.error, urllib.request

ROOMS = 'https://lobby.services.api.unity.com/v1/'
source = lambda p: open('Assets/Scripts/' + p, encoding='utf-8').read()
PROJECT = re.search(r'ProjectId = "([^"]+)"', source('UI/UnityLobby.cs')).group(1)
PROTOCOL = re.search(r'Protocol = "(\d+)"', source('RoomSession.cs')).group(1)


def ask(method, url, headers, body=None):
    r = urllib.request.Request(url, method=method, headers={**headers, 'Content-Type': 'application/json'}, data=None if body is None else json.dumps(body).encode())
    time.sleep(1.1)
    try:
        with urllib.request.urlopen(r, timeout=15) as a: text = a.read(); return json.loads(text) if text else {}
    except urllib.error.HTTPError as e: print('refused', method, e.code, e.read()[:200], flush=True)


who = ask('POST', 'https://player-auth.services.api.unity.com/v1/authentication/anonymous', {'ProjectId': PROJECT}, {})
me, auth = who['userId'], {'Authorization': 'Bearer ' + who['idToken']}
room = lambda method, path, body=None: ask(method, ROOMS + path, auth, body)
pack = lambda d: {k: {'value': v, 'visibility': 'member'} for k, v in d.items()}
value = lambda d, k: ((d or {}).get(k) or {}).get('value') or ''
mine = {'id': me, 'data': pack({'name': 'منى', 'avatar': 'avatar_04_student', 'ride': 'scooter', 'cards': '', 'theme': 'general', 'req': '', 't': '0'})}

r = room('POST', 'create', {'name': 'room', 'maxPlayers': 4, 'isPrivate': True, 'player': mine,
                            'data': pack({'v': PROTOCOL, 'size': '28', 'minutes': '15', 'ai': '0', 'm': '0', 'plan': ''})})
id_, code = r['id'], r['lobbyCode']
open(sys.argv[1], 'w').write(code)
print('room', code, flush=True)
start, kept = time.time(), 0
while len(r['players']) < 2 and time.time() - start < 240:
    if time.time() - kept > 12: room('POST', id_ + '/heartbeat', {}); kept = time.time()
    r = room('GET', id_) or r
if len(r['players']) < 2: print('the phone never came'); room('DELETE', f'{id_}/players/{me}'); sys.exit(1)
print('the phone joined as', [value(p['data'], 'name') for p in r['players']], flush=True)
time.sleep(5)
room('DELETE', f'{id_}/players/{me}')
r = room('POST', 'joinbycode', {'lobbyCode': code, 'player': mine})
print('back in; the phone is host:', r['hostId'] != me, flush=True)

start, beat, shown, turn = time.time(), 0, 0, 0
while time.time() - start < 130:
    r = room('GET', id_)
    if not r: break
    moves = ''.join(value(r['data'], f'l{i}') for i in range(13)).split(';')[:-1]
    for m in moves[shown:]: print('decision', m, flush=True)
    if value(r['data'], 'plan') and shown == 0 and beat == 0: print('match started', value(r['data'], 'plan')[:300], flush=True)
    shown, beat, turn = len(moves), beat + 1, turn + 1
    choice = 'rpeo'[turn % 4]
    room('POST', f'{id_}/players/{me}', {'data': pack({'t': str(beat), 'req': f"{value(r['data'], 'm')}:{shown}:{choice}"})})
room('DELETE', f'{id_}/players/{me}')
print('played', shown, 'decisions')
