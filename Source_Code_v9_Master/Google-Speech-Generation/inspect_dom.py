import urllib.request
import json
import time

code = """
return {
  title: document.title,
  url: window.location.href,
  headings: Array.from(document.querySelectorAll('h1, h2, h3')).map(e => e.innerText.trim()).filter(Boolean),
  buttons: Array.from(document.querySelectorAll('button, [role="button"], a')).map(e => (e.innerText || e.getAttribute('aria-label') || '').trim()).filter(Boolean).slice(0, 40),
  inputs: Array.from(document.querySelectorAll('textarea, input, [contenteditable="true"]')).map(e => ({
    tag: e.tagName,
    placeholder: e.getAttribute('placeholder') || '',
    aria: e.getAttribute('aria-label') || ''
  }))
};
"""

body = json.dumps({'action': 'eval_js', 'payload': {'code': code}}).encode('utf-8')
req = urllib.request.Request('http://127.0.0.1:17842/enqueue', data=body, headers={'Content-Type': 'application/json'})
with urllib.request.urlopen(req) as res:
    job_id = json.load(res)['id']

for _ in range(10):
    time.sleep(1.0)
    with urllib.request.urlopen(f'http://127.0.0.1:17842/job/{job_id}') as res:
        data = json.load(res)
        state = data.get('job', {}).get('state')
        if state in ('completed', 'failed'):
            print(json.dumps(data, indent=2, ensure_ascii=False))
            break
