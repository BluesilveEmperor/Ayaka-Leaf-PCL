"""Offline Linux collaboration test. Both EasyTier helpers and the host are fixtures."""
import json
import os
import subprocess
import sys
import tempfile
import time
import urllib.request
from pathlib import Path

CORE = '''#!/usr/bin/env python3
import http.server,sys,time
from pathlib import Path
rpc = sys.argv[sys.argv.index("-r")+1].split(":")[1]
class Project(http.server.BaseHTTPRequestHandler):
    def log_message(self,*args): pass
    def do_GET(self):
        self.send_response(200)
        self.end_headers()
        self.wfile.write(b'<meta name="ol-csrfToken" content="fixture">')
    def do_POST(self):
        form=self.rfile.read(int(self.headers["Content-Length"]))
        self.send_response(200 if b"_csrf=fixture" in form else 400)
        if self.path=="/login": self.send_header("Set-Cookie","overleaf.sid=fixture; Path=/")
        self.end_headers()
        self.wfile.write(b'{"redir":"/project"}')
while not Path(rpc).exists():time.sleep(.02)
http.server.HTTPServer(("127.0.0.1",int(Path(rpc).read_text())),Project).serve_forever()
'''
CLI = '''#!/usr/bin/env python3
import sys,json
from pathlib import Path
if sys.argv[-1]=="peer":
    print(json.dumps([{"hostname":"ayaka-host-30721-1","ipv4":"10.8.0.1","cost":"p2p"}]))
elif "port-forward" in sys.argv:
    Path(sys.argv[2].split(":")[1]).write_text(sys.argv[-2].split(":")[1])
else:
    print("[]")
'''
with tempfile.TemporaryDirectory() as root:
    for name, script in [('easytier-core', CORE), ('easytier-cli', CLI)]:
        tool = Path(root) / name
        tool.write_text(script)
        tool.chmod(0o700)
    env = dict(os.environ, AYAKA_NO_BROWSER='1', AYAKA_EASYTIER_DIR=root, AYAKA_DATA_DIR=root)
    process = subprocess.Popen([sys.argv[1], 'ui'], stdout=subprocess.PIPE, env=env)
    try:
        process.stdout.readline()
        base, token = process.stdout.readline().decode().strip().split('#')
        def api(action, **params):
            request = urllib.request.Request(base+'api', data=json.dumps(dict(action=action, **params)).encode(), headers={'X-Ayaka':token})
            with urllib.request.urlopen(request, timeout=5) as response:
                return json.load(response)
        def wait_for(phase):
            for _ in range(140):
                state = api('status')
                if state['phase']==phase:
                    return state
                assert state['phase']!='Error', state
                time.sleep(.12)
            raise AssertionError(state)
        for attempt in range(2):
            api('join',code='A/2222-2222-2222-2222',name='Lin')
            state=wait_for('Ready')
            assert not state['retry'] and state['email'].startswith('lin.'),state
            if attempt:
                assert state['email']==email
            email=state['email']
            port=state['languages'][0][1]
            url=api('open',port=port)['grant']
            assert '/open/' in url and 'fixture' not in url
            opener=urllib.request.build_opener(urllib.request.HTTPRedirectHandler())
            with opener.open(url, timeout=4) as response:
                assert response.url==f'http://127.0.0.1:{port}/project'
            api('leave')
            wait_for('Idle')
            assert not list(Path(root,'sessions').glob('*.toml'))
        api('quit')
        assert process.wait(timeout=6)==0
        print('PASS: two joins, account persistence, pairing, browser redirect, session cleanup')
    finally:
        if process.poll() is None:process.terminate()
