import os,sys,tempfile,subprocess,time,socket,json,urllib.request,urllib.error
from pathlib import Path
server=Path(r'R:\Google-AI Studio\RAVIX-Speech-Assistant\bridge\server.py')
with tempfile.TemporaryDirectory() as temp:
    sock=socket.socket();sock.bind(('127.0.0.1',0));port=sock.getsockname()[1];sock.close()
    env=os.environ.copy();env['SPEECH_BRIDGE_DATA']=temp
    process=subprocess.Popen([sys.executable,str(server),'--port',str(port)],env=env,stdout=subprocess.DEVNULL,stderr=subprocess.PIPE)
    try:
        tokenfile=Path(temp)/'pairing-token.txt'
        for _ in range(100):
            if tokenfile.exists(): break
            time.sleep(.05)
        token=tokenfile.read_text();base=f'http://127.0.0.1:{port}'
        opener=urllib.request.build_opener(urllib.request.ProxyHandler({}))
        def req(path,body=None,auth=True):
            headers={'Authorization':'Bearer '+token} if auth else {}
            if body is not None:headers['Content-Type']='application/json'
            return json.load(opener.open(urllib.request.Request(base+path,data=json.dumps(body).encode() if body is not None else None,headers=headers),timeout=3))
        for _ in range(100):
            try:req('/status');break
            except (OSError,urllib.error.URLError):time.sleep(.05)
        try:req('/status',auth=False);raise AssertionError('unauthorized accepted')
        except urllib.error.HTTPError as e:assert e.code==401
        for action in ('scan','fill','prepare_turn','run_turn','download'):
            job=req('/enqueue',{'action':action,'payload':{}})['id']
            assert req('/next')['job']['id']==job
            assert req('/next')['job'] is None
            assert req('/result',{'id':job,'result':{'ok':True}})['ok']
        assert all(j['state']=='completed' for j in req('/status')['jobs'])
        try:req('/enqueue',{'action':'execute_arbitrary_code','payload':{}});raise AssertionError('unsafe action accepted')
        except urllib.error.HTTPError as e:assert e.code==400
        print('PASS: authorization, 5 allowed actions, at-most-once dispatch, result and rejection')
    finally:
        process.terminate();process.wait(timeout=5)
