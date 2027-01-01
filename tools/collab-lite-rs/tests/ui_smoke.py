import os, subprocess,sys,urllib.request as u,urllib.error as e,json,tempfile,time
with tempfile.TemporaryDirectory() as d:
 env=dict(os.environ,AYAKA_DATA_DIR=d,AYAKA_NO_BROWSER='1',AYAKA_EASYTIER_DIR=d)
 exe=sys.argv[1]
 p=subprocess.Popen([exe,'ui'],stdout=subprocess.PIPE,env=env)
 try:
  p.stdout.readline()
  base,token=p.stdout.readline().decode().strip().split('#')
  def call(action,key=token,host=None,**params):
   headers={'X-Ayaka':key}
   if host:headers['Host']=host
   r=u.urlopen(u.Request(base+'api',data=json.dumps(dict(action=action,**params)).encode(),headers=headers),timeout=5)
   return json.load(r)
  assert b'Ayaka' in u.urlopen(base,timeout=3).read()
  for kw in [dict(key='bad'),dict(host='example.test'),dict(action='open',port=1)]:
   try:call(**dict({'action':'status'},**kw))
   except e.HTTPError as err:assert err.code in (403,409)
   else:raise ValueError('denial expected')
  assert call('status')['phase']=='Idle'
  call('join',code='invalid',name='sample')
  for _ in range(30):
   m=call('status')
   if m['phase']=='Error':break
   time.sleep(.1)
  assert m['phase']=='Error' and 'password' not in m and 'code' not in m,m
  call('leave')
  for _ in range(30):
   if call('status')['phase']=='Idle':break
   time.sleep(.1)
  assert call('status')['phase']=='Idle'
  call('quit')
  assert p.wait(timeout=6)==0
  print('PASS: UI, token, host, port, join error, leave, shutdown')
 finally:
  if p.poll() is None:p.kill()
