"""Two real players on the real server, right after it was sent to Unity.

Makes a room, opens a match, lets both play, tries to cheat, and checks that the
room shows what the server decided. Uses only what any phone has: anonymous
sign-in. Prints how long the calls take.
"""
import json, re, sys, time, urllib.error, urllib.request

ROOMS = 'https://lobby.services.api.unity.com/v1/'
source = lambda p: open('Assets/Scripts/' + p, encoding='utf-8').read()
PROJECT = re.search(r'ProjectId = "([^"]+)"', source('UI/UnityLobby.cs')).group(1)
PROTOCOL = re.search(r'Protocol = "(\d+)"', source('RoomSession.cs')).group(1)
SERVER = f'https://cloud-code.services.api.unity.com/v1/projects/{PROJECT}/modules/BankTable/'
times = []


def ask(method, url, headers, body=None):
    r = urllib.request.Request(url, method=method, headers={**headers, 'Content-Type': 'application/json'}, data=None if body is None else json.dumps(body).encode())
    try:
        with urllib.request.urlopen(r, timeout=30) as a:
            text = a.read()
            return json.loads(text) if text else {}
    except urllib.error.HTTPError as e:
        sys.exit(f'refused: {method} {url.split("?")[0]} {e.code} {e.read()[:600].decode(errors="replace")}')


class Reply(dict):
    def __getitem__(self, name): return self.get(name.lower())


class Player:
    def __init__(self):
        who = ask('POST', 'https://player-auth.services.api.unity.com/v1/authentication/anonymous', {'ProjectId': PROJECT}, {})
        self.id, self.auth = who['userId'], {'Authorization': 'Bearer ' + who['idToken']}

    def room(self, method, path, body=None):
        time.sleep(1.1)  # the room service allows one call a second
        return ask(method, ROOMS + path, self.auth, body)

    def server(self, function, **params):
        start = time.time()
        reply = ask('POST', SERVER + function, self.auth, {'params': params})['output']
        times.append(time.time() - start)
        if len(times) == 2: print('a reply looks like', json.dumps(reply)[:400], flush=True)
        if not isinstance(reply, dict): return reply
        # Unity decides about capitals and may leave out what is empty
        return Reply({k.lower(): v for k, v in reply.items()})


def check(ok, what):
    print('ok' if ok else 'WRONG', what, flush=True)
    if not ok: sys.exit(1)


pack = lambda d: {k: {'value': v, 'visibility': 'member'} for k, v in d.items()}
seat = lambda p, name: {'id': p.id, 'data': pack({'name': name, 'avatar': 'avatar_04_student', 'ride': 'scooter', 'cards': ''})}
a, b = Player(), Player()
start = time.time()
hello = a.server('Hello')
while hello != PROTOCOL and time.time() - start < 180:  # Unity takes a while to swap the running version
    time.sleep(5)
    hello = a.server('Hello')
print(f'the new version answered after {time.time() - start:.0f} s')
del times[1:]
check(hello == PROTOCOL, f'the server has the rules of version {hello}, the game {PROTOCOL}')
lobby = a.room('POST', 'create', {'name': 'smoke', 'maxPlayers': 4, 'isPrivate': True, 'player': seat(a, 'A'),
                                 'data': pack({'v': PROTOCOL, 'size': '28', 'minutes': '15', 'ai': '1', 'm': '0', 'plan': ''})})
room = lobby['id']
try:
    b.room('POST', 'joinbycode', {'lobbyCode': lobby['lobbyCode'], 'player': seat(b, 'B')})
    check(b.server('Open', room=room)['Error'] == 'not_host', 'a guest cannot open the match')
    at = a.server('Open', room=room)
    check(at['Error'] is None, f'the match is open: {at}')
    seats, tried = [a, b], 0
    for step in range(12):
        if at['Seat'] > 1:  # the computer has the next word, and the server plays it
            at = a.server('Play', room=room, match=at['Match'], step=at['Count'], choice='')
            continue
        on, other = seats[at['Seat']], seats[1 - at['Seat']]
        if tried < 2:
            tried += 1
            check(other.server('Play', room=room, match=at['Match'], step=at['Count'], choice=at['Otherwise'])['Error'] == 'not_yours', 'nobody plays for another')
            check(on.server('Play', room=room, match=at['Match'], step=at['Count'], choice='h1')['Error'] == 'not_allowed', 'nothing against the rules')
        now = on.server('Play', room=room, match=at['Match'], step=at['Count'], choice=at['Otherwise'])
        check(now['Error'] is None and now['Count'] > at['Count'], f'decision {at["Count"]}: {now["Log"]} cash {now["Cash"]}')
        at = now
    whole = a.server('Play', room=room, match=at['Match'], step=0, choice='')['Log']
    shown = a.room('GET', room)['data']
    log = ''.join((shown.get(f'l{i}') or {}).get('value') or '' for i in range(13))
    check(log.startswith(whole) or whole.startswith(log) and len(log) > 0, f'the room shows the match: {len(log)} letters')
finally:
    a.room('DELETE', room)
print(f'{len(times)} calls: first {times[0]:.2f} s, others {min(times[1:]):.2f} to {max(times[1:]):.2f} s, {sum(times[1:]) / len(times[1:]):.2f} s on average')
